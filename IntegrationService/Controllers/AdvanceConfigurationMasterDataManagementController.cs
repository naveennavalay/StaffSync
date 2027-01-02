using DALStaffSync;
using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/advance-configuration-master-data")]
    public sealed class AdvanceConfigurationMasterDataManagementController : ApiController
    {
        [HttpGet, Route("list/{adminEmployeeId:int}")]
        public IHttpActionResult GetList(int adminEmployeeId)
        {
            if (!Trusted()) return UnauthorizedResult("The Advance Configuration request is not authorised.");
            if (adminEmployeeId <= 0) return BadRequest("A valid administrator identity is required.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Client information could not be resolved." });

                DataTable table = new clsAdvanceTypeMas().GetAdvanceTypeList(clientId) ?? new DataTable();
                var typeDal = new clsAdvanceTypeMas();
                var configDal = new clsAdvanceTypeConfigInfo();

                var items = table.Rows.Cast<DataRow>()
                    .Where(r => !table.Columns.Contains("IsDeleted") ||
                                r["IsDeleted"] == DBNull.Value || !Convert.ToBoolean(r["IsDeleted"]))
                    .Select(r =>
                    {
                        int id = Convert.ToInt32(r["AdvanceTypeID"]);
                        var config = configDal.GetAdvanceTypeConfigByID(id);
                        return new
                        {
                            AdvanceTypeID = id,
                            AdvanceCode = table.Columns.Contains("AdvanceTypeCode") ? Convert.ToString(r["AdvanceTypeCode"]) : "",
                            AdvanceTitle = table.Columns.Contains("AdvanceTypeTitle") ? Convert.ToString(r["AdvanceTypeTitle"]) : "",
                            IsActive = table.Columns.Contains("IsActive") && r["IsActive"] != DBNull.Value && Convert.ToBoolean(r["IsActive"]),
                            AdvanceTypeConfigID = config == null ? 0 : config.AdvanceTypeConfigID,
                            BasedOnNetOrGross = config == null ? "Gross Salary" : config.BasedOnNetOrGross,
                            MaxPerOfNetOrGross = config == null ? "Percentage" : config.MaxPerOfNetOrGross,
                            MaxPercentage = config == null ? 0 : config.MaxPercentage,
                            MaxFixed = config == null ? 0 : config.MaxFixed,
                            MaxTenure = config == null ? 0 : config.MaxTenure,
                            ApprovalRequired = config != null && config.ApprovalRequired,
                            InterestRequired = config != null && config.InterestRequired,
                            AutoDeductFromSalary = config != null && config.AutoDeductFromSalary,
                            AllowPause = config != null && config.AllowPause,
                            RecoveryRequired = config != null && config.RecoveryRequired,
                            IncludeInSalary = config != null && config.IncludeInSalary,
                            AutoRecoveryFromNextSalary = config != null && config.AutoRecoveryFromNextSalary,
                            WaiverAllowed = config != null && config.WaiverAllowed
                        };
                    }).OrderBy(x => x.AdvanceTitle).ToList();

                return Ok(new { success = true, items, total = items.Count });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Advance Configuration list failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Advance configurations could not be loaded." });
            }
        }


        [HttpGet, Route("dashboard/{adminEmployeeId:int}")]
        public IHttpActionResult Dashboard(int adminEmployeeId)
        {
            if (!Trusted()) return UnauthorizedResult("The Advance Configuration request is not authorised.");
            if (adminEmployeeId <= 0) return BadRequest("A valid administrator identity is required.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0) return NotFound();

                DataTable table = new clsAdvanceTransaction().GetAdvanceConfigurationDashboard(clientId)
                    ?? new DataTable();

                var items = table.Rows.Cast<DataRow>().Select(r => new
                {
                    AdvanceTypeID = Convert.ToInt32(r["AdvanceTypeID"]),
                    EmployeeCount = Convert.ToInt32(r["EmployeeCount"]),
                    IssuedAmount = Convert.ToDecimal(r["IssuedAmount"]),
                    RepaymentReceivedAmount = Convert.ToDecimal(r["RepaymentReceivedAmount"]),
                    OutstandingBalance = Convert.ToDecimal(r["OutstandingBalance"])
                }).ToList();

                decimal issued = items.Sum(x => x.IssuedAmount);
                decimal repaid = items.Sum(x => x.RepaymentReceivedAmount);
                decimal balance = items.Sum(x => x.OutstandingBalance);
                decimal denominator = issued + repaid + balance;
                decimal issuedPct = denominator > 0 ? Math.Round((issued / denominator) * 100m, 2) : 0m;
                decimal repaidPct = denominator > 0 ? Math.Round((repaid / denominator) * 100m, 2) : 0m;
                decimal balancePct = denominator > 0 ? Math.Round((balance / denominator) * 100m, 2) : 0m;

                return Ok(new
                {
                    success = true,
                    items,
                    summary = new
                    {
                        IssuedAmount = issued,
                        RepaymentReceivedAmount = repaid,
                        OutstandingBalance = balance,
                        IssuedPercentage = issuedPct,
                        RepaymentReceivedPercentage = repaidPct,
                        OutstandingBalancePercentage = balancePct
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Advance Configuration dashboard failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "Advance Configuration dashboard information could not be loaded." });
            }
        }

        [HttpPost, Route("create/{adminEmployeeId:int}")]
        public IHttpActionResult Create(int adminEmployeeId, AdvanceConfigurationSaveRequest input)
        {
            if (!Trusted()) return UnauthorizedResult("The Advance Configuration request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || String.IsNullOrWhiteSpace(input.AdvanceTitle))
                return BadRequest("Advance Title is required.");
            if (!Valid(input)) return BadRequest("Enter valid Advance Configuration values.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0) return NotFound();

                var typeDal = new clsAdvanceTypeMas();
                if (typeDal.GetAdvanceTypeByTitle(input.AdvanceTitle.Trim()) > 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "An Advance Type with this title already exists." });

                int inserted = typeDal.InsertAdvanceType("", input.AdvanceTitle.Trim(), input.IsActive, false, clientId);
                if (inserted <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Advance Type could not be created." });

                int advanceTypeId = typeDal.GetAdvanceTypeByTitle(input.AdvanceTitle.Trim());
                if (advanceTypeId <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Advance Type was created but its ID could not be retrieved." });

                int configInserted = new clsAdvanceTypeConfigInfo().InsertAdvanceTypeConfig(
                    advanceTypeId, input.AutoDeductFromSalary, input.BasedOnNetOrGross,
                    input.MaxPerOfNetOrGross, input.MaxPercentage, input.MaxFixed,
                    input.IncludeInSalary, input.RecoveryRequired, input.AutoRecoveryFromNextSalary,
                    input.InterestRequired, input.ApprovalRequired, input.AllowPause,
                    input.WaiverAllowed, input.MaxTenure);

                if (configInserted <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Advance Type was created, but its configuration could not be saved." });

                return Ok(new { success = true, message = "Advance Configuration created successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Advance Configuration create failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Advance Configuration could not be created." });
            }
        }

        [HttpPost, Route("update/{adminEmployeeId:int}")]
        public IHttpActionResult Update(int adminEmployeeId, AdvanceConfigurationSaveRequest input)
        {
            if (!Trusted()) return UnauthorizedResult("The Advance Configuration request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.AdvanceTypeID <= 0 || String.IsNullOrWhiteSpace(input.AdvanceTitle))
                return BadRequest("Valid Advance Configuration details are required.");
            if (!Valid(input)) return BadRequest("Enter valid Advance Configuration values.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0) return NotFound();

                var typeDal = new clsAdvanceTypeMas();
                var types = typeDal.GetAdvanceTypeList(clientId);
                bool belongs = types != null && types.Rows.Cast<DataRow>().Any(r =>
                    Convert.ToInt32(r["AdvanceTypeID"]) == input.AdvanceTypeID);
                if (!belongs) return NotFound();

                string existingCode = types.Rows.Cast<DataRow>()
                    .Where(r => Convert.ToInt32(r["AdvanceTypeID"]) == input.AdvanceTypeID)
                    .Select(r => Convert.ToString(r["AdvanceTypeCode"]))
                    .FirstOrDefault() ?? String.Empty;

                int changed = typeDal.UpdateAdvanceType(
                    input.AdvanceTypeID,
                    String.IsNullOrWhiteSpace(input.AdvanceCode) ? existingCode : input.AdvanceCode,
                    input.AdvanceTitle.Trim(),
                    input.IsActive, false);
                if (changed <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Advance Type could not be updated." });

                var configDal = new clsAdvanceTypeConfigInfo();
                var existing = configDal.GetAdvanceTypeConfigByID(input.AdvanceTypeID);
                int configChanged = existing == null
                    ? configDal.InsertAdvanceTypeConfig(input.AdvanceTypeID, input.AutoDeductFromSalary,
                        input.BasedOnNetOrGross, input.MaxPerOfNetOrGross, input.MaxPercentage, input.MaxFixed,
                        input.IncludeInSalary, input.RecoveryRequired, input.AutoRecoveryFromNextSalary,
                        input.InterestRequired, input.ApprovalRequired, input.AllowPause, input.WaiverAllowed, input.MaxTenure)
                    : configDal.UpdateAdvanceTypeConfig(existing.AdvanceTypeConfigID, input.AdvanceTypeID,
                        input.AutoDeductFromSalary, input.BasedOnNetOrGross, input.MaxPerOfNetOrGross,
                        input.MaxPercentage, input.MaxFixed, input.IncludeInSalary, input.RecoveryRequired,
                        input.AutoRecoveryFromNextSalary, input.InterestRequired, input.ApprovalRequired,
                        input.AllowPause, input.WaiverAllowed, input.MaxTenure);

                return configChanged > 0
                    ? (IHttpActionResult)Ok(new { success = true, message = "Advance Configuration updated successfully." })
                    : Content(HttpStatusCode.Conflict, new { success = false, message = "Advance Type was updated, but its configuration could not be saved." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Advance Configuration update failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Advance Configuration could not be updated." });
            }
        }

        [HttpPost, Route("status/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateStatus(int adminEmployeeId, AdvanceConfigurationStatusRequest input)
        {
            if (!Trusted()) return UnauthorizedResult("The Advance Configuration request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.AdvanceTypeID <= 0) return BadRequest("A valid Advance Type is required.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                var types = new clsAdvanceTypeMas().GetAdvanceTypeList(clientId);
                var row = types == null ? null : types.Rows.Cast<DataRow>().FirstOrDefault(r => Convert.ToInt32(r["AdvanceTypeID"]) == input.AdvanceTypeID);
                if (row == null) return NotFound();
                int changed = new clsAdvanceTypeMas().UpdateAdvanceType(input.AdvanceTypeID,
                    Convert.ToString(row["AdvanceTypeCode"]), Convert.ToString(row["AdvanceTypeTitle"]), input.IsActive, false);
                return changed > 0
                    ? (IHttpActionResult)Ok(new { success = true, message = input.IsActive ? "Advance Configuration enabled successfully." : "Advance Configuration disabled successfully." })
                    : Content(HttpStatusCode.Conflict, new { success = false, message = "Advance Configuration status could not be updated." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Advance Configuration status update failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Advance Configuration status could not be updated." });
            }
        }

        [HttpPost, Route("delete/{adminEmployeeId:int}")]
        public IHttpActionResult Delete(int adminEmployeeId, AdvanceConfigurationStatusRequest input)
        {
            if (!Trusted()) return UnauthorizedResult("The Advance Configuration request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.AdvanceTypeID <= 0) return BadRequest("A valid Advance Type is required.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                var types = new clsAdvanceTypeMas().GetAdvanceTypeList(clientId);
                var row = types == null ? null : types.Rows.Cast<DataRow>().FirstOrDefault(r => Convert.ToInt32(r["AdvanceTypeID"]) == input.AdvanceTypeID);
                if (row == null) return NotFound();

                var config = new clsAdvanceTypeConfigInfo().GetAdvanceTypeConfigByID(input.AdvanceTypeID);
                if (config != null && config.AdvanceTypeConfigID > 0)
                    new clsAdvanceTypeConfigInfo().DeleteAdvanceTypeConfig(config.AdvanceTypeConfigID);
                int changed = new clsAdvanceTypeMas().DeleteAdvanceType(input.AdvanceTypeID);
                return changed > 0
                    ? (IHttpActionResult)Ok(new { success = true, message = "Advance Configuration deleted successfully." })
                    : Content(HttpStatusCode.Conflict, new { success = false, message = "Advance Configuration could not be deleted." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Advance Configuration delete failed: {0}", ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Advance Configuration could not be deleted." });
            }
        }

        [HttpGet, Route("audit/{advanceTypeId:int}/{adminEmployeeId:int}")]
        public IHttpActionResult Audit(int adminEmployeeId, int advanceTypeId)
        {
            if (!Trusted()) return UnauthorizedResult("The Advance Configuration audit request is not authorised.");
            return Ok(new { success = true, items = new object[0] });
        }

        private static bool Valid(AdvanceConfigurationSaveRequest x)
        {
            if (x.MaxTenure <= 0 || x.MaxPercentage < 0 || x.MaxPercentage > 100 || x.MaxFixed < 0) return false;
            return (String.Equals(x.MaxPerOfNetOrGross, "Percentage", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(x.MaxPerOfNetOrGross, "Fixed", StringComparison.OrdinalIgnoreCase)) &&
                   (String.Equals(x.BasedOnNetOrGross, "Gross Salary", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(x.BasedOnNetOrGross, "Net Salary", StringComparison.OrdinalIgnoreCase));
        }

        private bool Trusted()
        {
            string expected = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            IEnumerable<string> values;
            if (String.IsNullOrWhiteSpace(expected) || !Request.Headers.TryGetValues("X-StaffSync-Profile-Key", out values)) return false;
            string supplied = values.FirstOrDefault();
            if (String.IsNullOrWhiteSpace(supplied)) return false;
            byte[] a = Encoding.UTF8.GetBytes(expected), b = Encoding.UTF8.GetBytes(supplied);
            if (a.Length != b.Length) return false;
            int diff = 0; for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        private IHttpActionResult UnauthorizedResult(string message)
            => Content(HttpStatusCode.Unauthorized, new { success = false, message });
    }

    public sealed class AdvanceConfigurationSaveRequest
    {
        public int AdvanceTypeID { get; set; }
        public int AdvanceTypeConfigID { get; set; }
        public string AdvanceCode { get; set; }
        public string AdvanceTitle { get; set; }
        public bool IsActive { get; set; }
        public string BasedOnNetOrGross { get; set; }
        public string MaxPerOfNetOrGross { get; set; }
        public decimal MaxPercentage { get; set; }
        public decimal MaxFixed { get; set; }
        public decimal MaxTenure { get; set; }
        public bool ApprovalRequired { get; set; }
        public bool InterestRequired { get; set; }
        public bool AutoDeductFromSalary { get; set; }
        public bool AllowPause { get; set; }
        public bool RecoveryRequired { get; set; }
        public bool IncludeInSalary { get; set; }
        public bool AutoRecoveryFromNextSalary { get; set; }
        public bool WaiverAllowed { get; set; }
    }

    public sealed class AdvanceConfigurationStatusRequest
    {
        public int AdvanceTypeID { get; set; }
        public bool IsActive { get; set; }
    }
}

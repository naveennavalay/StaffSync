using DALStaffSync;
using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/deductions-list-master-data-management")]
    public sealed class DeductionsListMasterDataManagementController : ApiController
    {
        [HttpGet, Route("list/{adminEmployeeId:int}")]
        public IHttpActionResult GetList(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The Deductions List request is not authorised.");

            if (adminEmployeeId <= 0)
                return BadRequest("A valid administrator identity is required.");

            try
            {
                // GetDeductionList(string) filters only deleted rows and returns both
                // active and inactive records. An empty prefix returns every live deduction.
                DataTable table = new clsDeductionsInfo().GetDeductionList(String.Empty);
                var items = new List<DeductionModel>();

                foreach (DataRow row in table.Rows)
                {
                    items.Add(new DeductionModel
                    {
                        DedID = ReadInt(row, "DedID"),
                        DedCode = ReadString(row, "DedCode"),
                        DedTitle = ReadString(row, "DedTitle"),
                        DedDescription = ReadString(row, "DedDescription"),
                        IsFixed = ReadBool(row, "IsFixed"),
                        IsActive = ReadBool(row, "IsActive"),
                        IsDeleted = ReadBool(row, "IsDeleted"),
                        MaxCap = ReadDecimal(row, "MaxCap"),
                        VisibleInPayslip = ReadBool(row, "VisibleInPayslip"),
                        ProrataBasis = ReadBool(row, "ProrataBasis"),
                        OrderID = ReadInt(row, "OrderID"),
                        CalcFormula = ReadString(row, "CalcFormula"),
                        CompContribute = ReadBool(row, "CompContribute")
                    });
                }

                items = items.Where(x => !x.IsDeleted)
                    .OrderBy(x => x.DedTitle, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                return Ok(new
                {
                    success = true,
                    items,
                    totalDeductions = items.Count,
                    activeDeductions = items.Count(x => x.IsActive),
                    inactiveDeductions = items.Count(x => !x.IsActive)
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Deductions list retrieval failed for administrator {0}: {1}",
                    adminEmployeeId, ex);

                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Deductions information could not be retrieved."
                });
            }
        }

        [HttpPost, Route("create/{adminEmployeeId:int}")]
        public IHttpActionResult Create(int adminEmployeeId, DeductionSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The Deductions creation request is not authorised.");

            if (adminEmployeeId <= 0 || input == null)
                return BadRequest("Valid administrator and deduction details are required.");

            string title = (input.DedTitle ?? String.Empty).Trim();
            string description = (input.DedDescription ?? String.Empty).Trim();

            if (String.IsNullOrWhiteSpace(title))
                return BadRequest("Deduction Title is required.");

            if (String.IsNullOrWhiteSpace(description))
                return BadRequest("Deduction Description is required.");

            if (input.MaxCap < 0)
                return BadRequest("Maximum Cap cannot be negative.");

            try
            {
                var dal = new clsDeductionsInfo();

                if (dal.GetDeductionTitleByTitle(title) > 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "A deduction item with this title already exists."
                    });

                // The DAL generates the DDN-xxxx code. The supplied code is intentionally
                // not used for inserts, matching the desktop deduction implementation.
                int changed = dal.InsertDeduction(
                    String.Empty,
                    title,
                    description,
                    input.IsFixed,
                    input.IsActive,
                    false,
                    input.MaxCap,
                    input.VisibleInPayslip,
                    input.ProrataBasis);

                if (changed > 0)
                    return Ok(new { success = true, message = "Deduction item created successfully." });

                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Deduction item could not be created."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Deduction creation failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Deduction item could not be created."
                });
            }
        }

        [HttpPost, Route("update/{adminEmployeeId:int}")]
        public IHttpActionResult Update(int adminEmployeeId, DeductionSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The Deductions update request is not authorised.");

            if (adminEmployeeId <= 0 || input == null || input.DedID <= 0)
                return BadRequest("Valid administrator and deduction details are required.");

            string title = (input.DedTitle ?? String.Empty).Trim();
            string description = (input.DedDescription ?? String.Empty).Trim();

            if (String.IsNullOrWhiteSpace(title))
                return BadRequest("Deduction Title is required.");

            if (String.IsNullOrWhiteSpace(description))
                return BadRequest("Deduction Description is required.");

            if (input.MaxCap < 0)
                return BadRequest("Maximum Cap cannot be negative.");

            try
            {
                var dal = new clsDeductionsInfo();
                DeductionModel existing = dal.getSelectedDeductionInfo(input.DedID);

                if (existing == null || existing.DedID <= 0 || existing.IsDeleted)
                    return Content(HttpStatusCode.NotFound, new
                    {
                        success = false,
                        message = "The selected deduction was not found."
                    });

                int existingId = dal.GetDeductionTitleByTitle(title);
                if (existingId > 0 && existingId != input.DedID)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "A deduction item with this title already exists."
                    });

                int changed = dal.UpdateDeduction(
                    input.DedID,
                    existing.DedCode ?? input.DedCode ?? String.Empty,
                    title,
                    description,
                    input.IsFixed,
                    input.IsActive,
                    false,
                    input.MaxCap,
                    input.VisibleInPayslip,
                    input.ProrataBasis);

                if (changed > 0)
                    return Ok(new { success = true, message = "Deduction item updated successfully." });

                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Deduction item could not be updated."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Deduction update failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Deduction item could not be updated."
                });
            }
        }

        [HttpPost, Route("status/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateStatus(int adminEmployeeId, DeductionStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The Deductions status request is not authorised.");

            if (adminEmployeeId <= 0 || input == null || input.DedID <= 0)
                return BadRequest("A valid deduction item is required.");

            try
            {
                var dal = new clsDeductionsInfo();
                DeductionModel existing = dal.getSelectedDeductionInfo(input.DedID);

                if (existing == null || existing.DedID <= 0 || existing.IsDeleted)
                    return Content(HttpStatusCode.NotFound, new
                    {
                        success = false,
                        message = "The selected deduction was not found."
                    });

                // The supplied DAL does not expose a separate status method.
                // Reuse its existing UpdateDeduction method and preserve all other values.
                int changed = dal.UpdateDeduction(
                    existing.DedID,
                    existing.DedCode ?? String.Empty,
                    existing.DedTitle ?? String.Empty,
                    existing.DedDescription ?? String.Empty,
                    existing.IsFixed,
                    input.IsActive,
                    existing.IsDeleted,
                    existing.MaxCap,
                    existing.VisibleInPayslip,
                    existing.ProrataBasis);

                if (changed > 0)
                    return Ok(new
                    {
                        success = true,
                        message = input.IsActive
                            ? "Deduction item enabled successfully."
                            : "Deduction item disabled successfully."
                    });

                return Content(HttpStatusCode.NotFound, new
                {
                    success = false,
                    message = "Deduction status could not be updated."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Deduction status update failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Deduction status could not be updated."
                });
            }
        }

        [HttpPost, Route("delete/{adminEmployeeId:int}")]
        public IHttpActionResult Delete(int adminEmployeeId, DeductionStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The Deductions delete request is not authorised.");

            if (adminEmployeeId <= 0 || input == null || input.DedID <= 0)
                return BadRequest("A valid deduction item is required.");

            try
            {
                int changed = new clsDeductionsInfo().DeleteDeduction(input.DedID);

                if (changed > 0)
                    return Ok(new { success = true, message = "Deduction item deleted successfully." });

                return Content(HttpStatusCode.Conflict, new
                {
                    success = false,
                    message = "Deduction item could not be deleted."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Deduction deletion failed: {0}", ex);
                return Content(HttpStatusCode.Conflict, new
                {
                    success = false,
                    message = "Deduction item could not be deleted."
                });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string expected = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            IEnumerable<string> values;

            if (String.IsNullOrWhiteSpace(expected) ||
                !Request.Headers.TryGetValues("X-StaffSync-Profile-Key", out values))
                return false;

            string supplied = values.FirstOrDefault();
            if (String.IsNullOrWhiteSpace(supplied))
                return false;

            byte[] a = Encoding.UTF8.GetBytes(expected);
            byte[] b = Encoding.UTF8.GetBytes(supplied);

            if (a.Length != b.Length)
                return false;

            int difference = 0;
            for (int i = 0; i < a.Length; i++)
                difference |= a[i] ^ b[i];

            return difference == 0;
        }

        private IHttpActionResult UnauthorizedResult(string message)
            => Content(HttpStatusCode.Unauthorized, new { success = false, message });

        private static string ReadString(DataRow row, string column)
            => row.Table.Columns.Contains(column) && row[column] != DBNull.Value
                ? Convert.ToString(row[column]) ?? String.Empty
                : String.Empty;

        private static int ReadInt(DataRow row, string column)
            => row.Table.Columns.Contains(column) && row[column] != DBNull.Value
                ? Convert.ToInt32(row[column])
                : 0;

        private static decimal ReadDecimal(DataRow row, string column)
            => row.Table.Columns.Contains(column) && row[column] != DBNull.Value
                ? Convert.ToDecimal(row[column])
                : 0m;

        private static bool ReadBool(DataRow row, string column)
            => row.Table.Columns.Contains(column) && row[column] != DBNull.Value &&
               Convert.ToBoolean(row[column]);
    }

    public sealed class DeductionSaveRequest
    {
        public int DedID { get; set; }
        public string DedCode { get; set; }
        public string DedTitle { get; set; }
        public string DedDescription { get; set; }
        public bool IsFixed { get; set; }
        public bool IsActive { get; set; }
        public decimal MaxCap { get; set; }
        public bool VisibleInPayslip { get; set; }
        public bool ProrataBasis { get; set; }
    }

    public sealed class DeductionStatusRequest
    {
        public int DedID { get; set; }
        public bool IsActive { get; set; }
    }
}

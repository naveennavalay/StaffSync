using DALStaffSync;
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
    [RoutePrefix("api/reimbursements-list-master-data-management")]
    public sealed class ReimbursementsListMasterDataManagementController : ApiController
    {
        [HttpGet, Route("list/{adminEmployeeId:int}")]
        public IHttpActionResult GetList(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The Reimbursements List request is not authorised.");

            if (adminEmployeeId <= 0)
                return BadRequest("A valid administrator identity is required.");

            try
            {
                // The filter overload returns all non-deleted rows, including inactive records.
                DataTable table = new clsReimbursement().GetReimbursementList(String.Empty);
                List<ReimbursementListItem> items = ReadItems(table)
                    .Where(x => !x.IsDeleted)
                    .OrderBy(x => x.ReimbTitle, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                return Ok(new
                {
                    success = true,
                    items,
                    totalReimbursements = items.Count,
                    activeReimbursements = items.Count(x => x.IsActive),
                    inactiveReimbursements = items.Count(x => !x.IsActive)
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Reimbursements list retrieval failed for administrator {0}: {1}",
                    adminEmployeeId, ex);

                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Reimbursements information could not be retrieved."
                });
            }
        }

        [HttpPost, Route("create/{adminEmployeeId:int}")]
        public IHttpActionResult Create(int adminEmployeeId, ReimbursementSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The Reimbursement creation request is not authorised.");

            if (adminEmployeeId <= 0 || input == null)
                return BadRequest("Valid administrator and reimbursement details are required.");

            string title = (input.ReimbTitle ?? String.Empty).Trim();
            string description = (input.ReimbDescription ?? String.Empty).Trim();

            if (String.IsNullOrWhiteSpace(title))
                return BadRequest("Reimbursement Title is required.");

            if (String.IsNullOrWhiteSpace(description))
                return BadRequest("Reimbursement Description is required.");

            if (input.MaxCap < 0)
                return BadRequest("Maximum Cap cannot be negative.");

            try
            {
                var dal = new clsReimbursement();

                if (dal.GetReimbursementTitleByTitle(title) > 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "A reimbursement item with this title already exists."
                    });

                // The DAL generates the RIM-xxxx code, matching the desktop reimbursement form.
                int changed = dal.InsertReimbursement(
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
                    return Ok(new { success = true, message = "Reimbursement item created successfully." });

                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Reimbursement item could not be created."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Reimbursement creation failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Reimbursement item could not be created."
                });
            }
        }

        [HttpPost, Route("update/{adminEmployeeId:int}")]
        public IHttpActionResult Update(int adminEmployeeId, ReimbursementSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The Reimbursement update request is not authorised.");

            if (adminEmployeeId <= 0 || input == null || input.ReimbID <= 0)
                return BadRequest("Valid administrator and reimbursement details are required.");

            string title = (input.ReimbTitle ?? String.Empty).Trim();
            string description = (input.ReimbDescription ?? String.Empty).Trim();

            if (String.IsNullOrWhiteSpace(title))
                return BadRequest("Reimbursement Title is required.");

            if (String.IsNullOrWhiteSpace(description))
                return BadRequest("Reimbursement Description is required.");

            if (input.MaxCap < 0)
                return BadRequest("Maximum Cap cannot be negative.");

            try
            {
                var dal = new clsReimbursement();
                ReimbursementListItem existing = FindItem(dal, input.ReimbID);

                if (existing == null || existing.IsDeleted)
                    return Content(HttpStatusCode.NotFound, new
                    {
                        success = false,
                        message = "The selected reimbursement was not found."
                    });

                int existingId = dal.GetReimbursementTitleByTitle(title);
                if (existingId > 0 && existingId != input.ReimbID)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "A reimbursement item with this title already exists."
                    });

                int changed = dal.UpdateReimbursement(
                    input.ReimbID,
                    existing.ReimbCode ?? input.ReimbCode ?? String.Empty,
                    title,
                    description,
                    input.IsFixed,
                    input.IsActive,
                    false,
                    input.MaxCap,
                    input.VisibleInPayslip,
                    input.ProrataBasis);

                if (changed > 0)
                    return Ok(new { success = true, message = "Reimbursement item updated successfully." });

                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Reimbursement item could not be updated."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Reimbursement update failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Reimbursement item could not be updated."
                });
            }
        }

        [HttpPost, Route("status/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateStatus(int adminEmployeeId, ReimbursementStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The Reimbursement status request is not authorised.");

            if (adminEmployeeId <= 0 || input == null || input.ReimbID <= 0)
                return BadRequest("A valid reimbursement item is required.");

            try
            {
                var dal = new clsReimbursement();
                ReimbursementListItem existing = FindItem(dal, input.ReimbID);

                if (existing == null || existing.IsDeleted)
                    return Content(HttpStatusCode.NotFound, new
                    {
                        success = false,
                        message = "The selected reimbursement was not found."
                    });

                // Reuse the existing DAL UpdateReimbursement method and preserve other values.
                int changed = dal.UpdateReimbursement(
                    existing.ReimbID,
                    existing.ReimbCode ?? String.Empty,
                    existing.ReimbTitle ?? String.Empty,
                    existing.ReimbDescription ?? String.Empty,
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
                            ? "Reimbursement item enabled successfully."
                            : "Reimbursement item disabled successfully."
                    });

                return Content(HttpStatusCode.NotFound, new
                {
                    success = false,
                    message = "Reimbursement status could not be updated."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Reimbursement status update failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Reimbursement status could not be updated."
                });
            }
        }

        [HttpPost, Route("delete/{adminEmployeeId:int}")]
        public IHttpActionResult Delete(int adminEmployeeId, ReimbursementStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The Reimbursement delete request is not authorised.");

            if (adminEmployeeId <= 0 || input == null || input.ReimbID <= 0)
                return BadRequest("A valid reimbursement item is required.");

            try
            {
                int changed = new clsReimbursement().DeleteReimbursement(input.ReimbID);

                if (changed > 0)
                    return Ok(new { success = true, message = "Reimbursement item deleted successfully." });

                return Content(HttpStatusCode.NotFound, new
                {
                    success = false,
                    message = "Reimbursement item could not be deleted."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Reimbursement delete failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Reimbursement item could not be deleted."
                });
            }
        }

        private static ReimbursementListItem FindItem(clsReimbursement dal, int reimbursementId)
        {
            DataTable table = dal.GetReimbursementList(String.Empty);
            return ReadItems(table).FirstOrDefault(x => x.ReimbID == reimbursementId);
        }

        private static List<ReimbursementListItem> ReadItems(DataTable table)
        {
            var items = new List<ReimbursementListItem>();
            if (table == null)
                return items;

            foreach (DataRow row in table.Rows)
            {
                items.Add(new ReimbursementListItem
                {
                    ReimbID = ReadInt(row, "ReimbID"),
                    ReimbCode = ReadString(row, "ReimbCode"),
                    ReimbTitle = ReadString(row, "ReimbTitle"),
                    ReimbDescription = ReadString(row, "ReimbDescription"),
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

            return items;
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

    public sealed class ReimbursementListItem
    {
        public int ReimbID { get; set; }
        public string ReimbCode { get; set; }
        public string ReimbTitle { get; set; }
        public string ReimbDescription { get; set; }
        public bool IsFixed { get; set; }
        public bool IsActive { get; set; }
        public bool IsDeleted { get; set; }
        public decimal MaxCap { get; set; }
        public bool VisibleInPayslip { get; set; }
        public bool ProrataBasis { get; set; }
        public int OrderID { get; set; }
        public string CalcFormula { get; set; }
        public bool CompContribute { get; set; }
    }

    public sealed class ReimbursementSaveRequest
    {
        public int ReimbID { get; set; }
        public string ReimbCode { get; set; }
        public string ReimbTitle { get; set; }
        public string ReimbDescription { get; set; }
        public bool IsFixed { get; set; }
        public bool IsActive { get; set; }
        public decimal MaxCap { get; set; }
        public bool VisibleInPayslip { get; set; }
        public bool ProrataBasis { get; set; }
    }

    public sealed class ReimbursementStatusRequest
    {
        public int ReimbID { get; set; }
        public bool IsActive { get; set; }
    }
}

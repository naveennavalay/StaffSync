using DALStaffSync;
using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/earnings-list-master-data-management")]
    public sealed class EarningsListMasterDataManagementController : ApiController
    {
        [HttpGet, Route("list/{adminEmployeeId:int}")]
        public IHttpActionResult GetList(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Earnings List request is not authorised.");
            if (adminEmployeeId <= 0) return BadRequest("A valid administrator identity is required.");
            try
            {
                var items = new clsAllowenceInfo().GetAllAllowenceInfoList()
                    .Where(x => x != null && !x.IsDeleted).OrderBy(x => x.AllTitle).ToList();
                return Ok(new { success = true, items, totalEarnings = items.Count,
                    activeEarnings = items.Count(x => x.IsActive), inactiveEarnings = items.Count(x => !x.IsActive) });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Earnings list retrieval failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Earnings information could not be retrieved." });
            }
        }

        [HttpPost, Route("create/{adminEmployeeId:int}")]
        public IHttpActionResult Create(int adminEmployeeId, EarningSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Earnings creation request is not authorised.");
            if (adminEmployeeId <= 0 || input == null) return BadRequest("Valid administrator and Earnings details are required.");
            string title = (input.AllTitle ?? String.Empty).Trim();
            string description = (input.AllDescription ?? String.Empty).Trim();
            if (String.IsNullOrWhiteSpace(title)) return BadRequest("Earnings Title is required.");
            if (String.IsNullOrWhiteSpace(description)) return BadRequest("Earnings Description is required.");
            if (input.MaxCap < 0) return BadRequest("Maximum Cap cannot be negative.");
            try
            {
                var dal = new clsAllowenceInfo();
                if (dal.GetAllowenceTitleByTitle(title) > 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "An Earnings item with this title already exists." });
                int changed = dal.InsertAllowence(String.Empty, title, description, input.IsFixed, input.IsActive, false,
                    input.MaxCap, input.VisibleInPayslip, input.ProrataBasis);
                if (changed > 0) return Ok(new { success = true, message = "Earnings item created successfully." });
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Earnings item could not be created." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Earnings creation failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Earnings item could not be created." });
            }
        }

        [HttpPost, Route("update/{adminEmployeeId:int}")]
        public IHttpActionResult Update(int adminEmployeeId, EarningSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Earnings update request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.AllID <= 0) return BadRequest("Valid administrator and Earnings details are required.");
            string title = (input.AllTitle ?? String.Empty).Trim();
            string description = (input.AllDescription ?? String.Empty).Trim();
            if (String.IsNullOrWhiteSpace(title)) return BadRequest("Earnings Title is required.");
            if (String.IsNullOrWhiteSpace(description)) return BadRequest("Earnings Description is required.");
            if (input.MaxCap < 0) return BadRequest("Maximum Cap cannot be negative.");
            try
            {
                var dal = new clsAllowenceInfo();
                int existingId = dal.GetAllowenceTitleByTitle(title);
                if (existingId > 0 && existingId != input.AllID)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "An Earnings item with this title already exists." });
                int changed = dal.UpdateAllowence(input.AllID, input.AllCode ?? String.Empty, title, description,
                    input.IsFixed, input.IsActive, false, input.MaxCap, input.VisibleInPayslip, input.ProrataBasis);
                if (changed > 0) return Ok(new { success = true, message = "Earnings item updated successfully." });
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Earnings item could not be updated." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Earnings update failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Earnings item could not be updated." });
            }
        }

        [HttpPost, Route("status/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateStatus(int adminEmployeeId, EarningStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Earnings status request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.AllID <= 0) return BadRequest("A valid Earnings item is required.");
            try
            {
                int changed = new clsAllowenceInfo().UpdateAllowenceStatus(input.AllID, input.IsActive);
                if (changed > 0) return Ok(new { success = true, message = input.IsActive ? "Earnings item enabled successfully." : "Earnings item disabled successfully." });
                return Content(HttpStatusCode.NotFound, new { success = false, message = "Earnings item was not found." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Earnings status update failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Earnings status could not be updated." });
            }
        }

        [HttpPost, Route("delete/{adminEmployeeId:int}")]
        public IHttpActionResult Delete(int adminEmployeeId, EarningStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Earnings delete request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.AllID <= 0) return BadRequest("A valid Earnings item is required.");
            try
            {
                int changed = new clsAllowenceInfo().DeleteAllowence(input.AllID);
                if (changed > 0) return Ok(new { success = true, message = "Earnings item deleted successfully." });
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Earnings item could not be deleted." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Earnings deletion failed: {0}", ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Earnings item could not be deleted." });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string expected = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            IEnumerable<string> values;
            if (String.IsNullOrWhiteSpace(expected) || !Request.Headers.TryGetValues("X-StaffSync-Profile-Key", out values)) return false;
            string supplied = values.FirstOrDefault();
            if (String.IsNullOrWhiteSpace(supplied)) return false;
            byte[] a = Encoding.UTF8.GetBytes(expected), b = Encoding.UTF8.GetBytes(supplied);
            if (a.Length != b.Length) return false;
            int difference = 0;
            for (int i = 0; i < a.Length; i++) difference |= a[i] ^ b[i];
            return difference == 0;
        }

        private IHttpActionResult UnauthorizedResult(string message)
            => Content(HttpStatusCode.Unauthorized, new { success = false, message });
    }

    public sealed class EarningSaveRequest
    {
        public int AllID { get; set; }
        public string AllCode { get; set; }
        public string AllTitle { get; set; }
        public string AllDescription { get; set; }
        public bool IsFixed { get; set; }
        public bool IsActive { get; set; }
        public decimal MaxCap { get; set; }
        public bool VisibleInPayslip { get; set; }
        public bool ProrataBasis { get; set; }
    }
    public sealed class EarningStatusRequest
    {
        public int AllID { get; set; }
        public bool IsActive { get; set; }
    }
}

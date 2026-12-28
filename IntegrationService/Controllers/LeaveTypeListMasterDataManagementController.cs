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
    [RoutePrefix("api/leave-type-list-master-data-management")]
    public sealed class LeaveTypeListMasterDataManagementController : ApiController
    {
        [HttpGet, Route("list/{adminEmployeeId:int}")]
        public IHttpActionResult GetList(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Leave Type request is not authorised.");
            if (adminEmployeeId <= 0) return BadRequest("A valid administrator identity is required.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Client information could not be resolved." });
                var items = new clsLeaveTypeMas().GetAllLeaveTypeInfoList() ?? new List<LeaveTypeInfoModel>();
                return Ok(new { success = true, items, totalLeaveTypes = items.Count, activeLeaveTypes = items.Count(x => x.IsActive), inactiveLeaveTypes = items.Count(x => !x.IsActive) });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Leave Type list retrieval failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Leave Type information could not be retrieved." });
            }
        }

        [HttpPost, Route("create/{adminEmployeeId:int}")]
        public IHttpActionResult Create(int adminEmployeeId, LeaveTypeSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Leave Type creation request is not authorised.");
            if (adminEmployeeId <= 0 || input == null) return BadRequest("Valid administrator and Leave Type details are required.");
            string title = (input.LeaveTypeTitle ?? String.Empty).Trim();
            if (String.IsNullOrWhiteSpace(title)) return BadRequest("Leave Type Title is required.");
            try
            {
                var dal = new clsLeaveTypeMas();
                if (dal.GetLeaveTypeMasInfoByName(title) > 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "A Leave Type with this title already exists." });
                int id = dal.InsertLeaveTypeInfo(String.Empty, title, input.IsPaid, input.IsActive, false,
                    input.IsCarryForwardAllowed, input.MaxCarryForwardAllowed, input.CarryForwardExpiryMonths, input.IsCarryForwardExpiryApplicable,
                    input.IsEncashmentAllowed, input.MaxLeaveDaysAllowedToEncash, input.IsEncashmentDuringEmploymentAllowed, input.IsEncashmentAtResignationAllowed,
                    input.IsLeaveAccrualApplicable, input.AccrualFrequency, input.IsApplicableDuringProbation, input.IsApplicableDuringNoticePeriod);
                if (id <= 0) return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Leave Type could not be created." });
                return Ok(new { success = true, message = "Leave Type created successfully.", id });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Leave Type creation failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Leave Type could not be created." });
            }
        }

        [HttpPost, Route("update/{adminEmployeeId:int}")]
        public IHttpActionResult Update(int adminEmployeeId, LeaveTypeSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Leave Type update request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.LeaveTypeID <= 0) return BadRequest("Valid administrator and Leave Type details are required.");
            string title = (input.LeaveTypeTitle ?? String.Empty).Trim();
            if (String.IsNullOrWhiteSpace(title)) return BadRequest("Leave Type Title is required.");
            try
            {
                var dal = new clsLeaveTypeMas();
                int existingId = dal.GetLeaveTypeMasInfoByName(title);
                if (existingId > 0 && existingId != input.LeaveTypeID) return Content(HttpStatusCode.Conflict, new { success = false, message = "A Leave Type with this title already exists." });
                var current = (dal.GetAllLeaveTypeInfoList() ?? new List<LeaveTypeInfoModel>()).FirstOrDefault(x => x.LeaveTypeID == input.LeaveTypeID);
                if (current == null) return NotFound();
                int changed = dal.UpadateLeaveTypeInfo(input.LeaveTypeID, current.LeaveCode, title, input.IsPaid, input.IsActive, false,
                    input.IsCarryForwardAllowed, input.MaxCarryForwardAllowed, input.CarryForwardExpiryMonths, input.IsCarryForwardExpiryApplicable,
                    input.IsEncashmentAllowed, input.MaxLeaveDaysAllowedToEncash, input.IsEncashmentDuringEmploymentAllowed, input.IsEncashmentAtResignationAllowed,
                    input.IsLeaveAccrualApplicable, input.AccrualFrequency, input.IsApplicableDuringProbation, input.IsApplicableDuringNoticePeriod);
                if (changed > 0)
                    return Ok(new { success = true, message = "Leave Type updated successfully." });

                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "Leave Type could not be updated." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Leave Type update failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Leave Type could not be updated." });
            }
        }

        [HttpPost, Route("status/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateStatus(int adminEmployeeId, LeaveTypeStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Leave Type status request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.LeaveTypeID <= 0) return BadRequest("A valid Leave Type is required.");
            try
            {
                var dal = new clsLeaveTypeMas();
                var item = (dal.GetAllLeaveTypeInfoList() ?? new List<LeaveTypeInfoModel>()).FirstOrDefault(x => x.LeaveTypeID == input.LeaveTypeID);
                if (item == null) return NotFound();
                int changed = dal.UpadateLeaveTypeInfo(item.LeaveTypeID, item.LeaveCode, item.LeaveTypeTitle, item.IsPaid, input.IsActive, false,
                    item.IsCarryForwardAllowed, item.MaxCarryForwardAllowed, item.CarryForwardExpiryMonths, item.IsCarryForwardExpiryApplicable,
                    item.IsEncashmentAllowed, item.MaxLeaveDaysAllowedToEncash, item.IsEncashmentDuringEmploymentAllowed, item.IsEncashmentAtResignationAllowed,
                    item.IsLeaveAccrualApplicable, item.AccrualFrequency, item.IsApplicableDuringProbation, item.IsApplicableDuringNoticePeriod);
                if (changed > 0)
                    return Ok(new
                    {
                        success = true,
                        message = input.IsActive
                            ? "Leave Type enabled successfully."
                            : "Leave Type disabled successfully."
                    });

                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "Leave Type status could not be updated." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Leave Type status update failed: {0}", ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Leave Type status could not be updated." });
            }
        }

        [HttpPost, Route("delete/{adminEmployeeId:int}")]
        public IHttpActionResult Delete(int adminEmployeeId, LeaveTypeStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Leave Type delete request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.LeaveTypeID <= 0) return BadRequest("A valid Leave Type is required.");
            try
            {
                int changed = new clsLeaveTypeMas().DeleteListTypeInfo(input.LeaveTypeID);
                if (changed > 0)
                    return Ok(new { success = true, message = "Leave Type deleted successfully." });

                return Content(HttpStatusCode.Conflict,
                    new { success = false, message = "Leave Type could not be deleted. It may be referenced by existing leave records." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Leave Type deletion failed: {0}", ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Leave Type could not be deleted. It may be referenced by existing leave records." });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            // Match the established authentication convention used by the
            // other working WebStaffSync master-data IntegrationService APIs.
            string configuredKey = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault()
                : null;

            if (String.IsNullOrWhiteSpace(configuredKey) ||
                configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" ||
                String.IsNullOrWhiteSpace(suppliedKey))
                return false;

            using (var sha = SHA256.Create())
            {
                byte[] a = sha.ComputeHash(Encoding.UTF8.GetBytes(configuredKey));
                byte[] b = sha.ComputeHash(Encoding.UTF8.GetBytes(suppliedKey));
                int difference = a.Length ^ b.Length;
                for (int i = 0; i < a.Length; i++)
                    difference |= a[i] ^ b[i];

                return difference == 0;
            }
        }
        private IHttpActionResult UnauthorizedResult(string message)
            => Content(HttpStatusCode.Unauthorized, new { success = false, message });
    }

    public sealed class LeaveTypeSaveRequest
    {
        public int LeaveTypeID { get; set; }
        public string LeaveTypeTitle { get; set; }
        public bool IsPaid { get; set; }
        public bool IsActive { get; set; }
        public bool IsCarryForwardAllowed { get; set; }
        public int MaxCarryForwardAllowed { get; set; }
        public int CarryForwardExpiryMonths { get; set; }
        public bool IsCarryForwardExpiryApplicable { get; set; }
        public bool IsEncashmentAllowed { get; set; }
        public int MaxLeaveDaysAllowedToEncash { get; set; }
        public bool IsEncashmentDuringEmploymentAllowed { get; set; }
        public bool IsEncashmentAtResignationAllowed { get; set; }
        public bool IsLeaveAccrualApplicable { get; set; }
        public int AccrualFrequency { get; set; }
        public bool IsApplicableDuringProbation { get; set; }
        public bool IsApplicableDuringNoticePeriod { get; set; }
    }
    public sealed class LeaveTypeStatusRequest { public int LeaveTypeID { get; set; } public bool IsActive { get; set; } }
}

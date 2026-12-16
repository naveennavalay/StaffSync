using System;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Http;
using DALStaffSync;
using Newtonsoft.Json;

namespace IntegrationService.Controllers
{
    /// <summary>
    /// Asset Allotment endpoints for WebStaffSync.
    /// All employee/client ownership checks and DAL calls remain server-side.
    /// </summary>
    [RoutePrefix("api/asset-allotment")]
    public sealed class AssetAllotmentController : ApiController
    {
        private bool IsTrustedWebStaffSyncRequest()
        {
            string expected = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string supplied = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault()
                : null;

            if (String.IsNullOrWhiteSpace(expected) || String.IsNullOrWhiteSpace(supplied) ||
                expected.Length != supplied.Length)
                return false;

            int difference = 0;
            for (int i = 0; i < expected.Length; i++)
                difference |= expected[i] ^ supplied[i];
            return difference == 0;
        }

        private bool IsAuthorizedEmployee(int employeeId, string permission)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return false;

            string result = new clsLogin().ValidateUserRolesAndResponsibilitiesInfo(employeeId, permission);
            return String.Equals(result, "Success", StringComparison.OrdinalIgnoreCase);
        }

        private int ResolveClientId(int employeeId)
        {
            return new clsEmployeeMaster().GetEmployeeClientID(employeeId);
        }

        [HttpGet, Route("requests/{employeeId:int}")]
        public IHttpActionResult Requests(int employeeId)
        {
            if (employeeId <= 0) return BadRequest("A valid employee identity is required.");
            if (!IsAuthorizedEmployee(employeeId, "add"))
                return Content(HttpStatusCode.Forbidden, new { success = false, message = "You are not authorised to generate Asset Allotment details." });

            try
            {
                int clientId = ResolveClientId(employeeId);
                if (clientId <= 0) return NotFound();

                var requests = new clsAssetRegister().getApprovedAssetInformationRequestList(clientId);
                return Ok(new { success = true, requests });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "Unable to load the approved Asset Request list.", detail = ex.Message });
            }
        }

        [HttpGet, Route("statuses/{employeeId:int}")]
        public IHttpActionResult Statuses(int employeeId)
        {
            if (employeeId <= 0) return BadRequest("A valid employee identity is required.");
            if (!IsAuthorizedEmployee(employeeId, "add"))
                return Content(HttpStatusCode.Forbidden, new { success = false, message = "You are not authorised to view Asset Status values." });

            try
            {
                int clientId = ResolveClientId(employeeId);
                if (clientId <= 0) return NotFound();

                var statuses = new clsAssetRegister().GetCurrentAssetStatus();
                return Ok(new { success = true, statuses });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "Unable to load Asset Status values.", detail = ex.Message });
            }
        }

        [HttpGet, Route("request/{employeeId:int}/{assetRequestId:int}")]
        public IHttpActionResult RequestDetails(int employeeId, int assetRequestId)
        {
            if (employeeId <= 0 || assetRequestId <= 0)
                return BadRequest("A valid employee and asset request are required.");
            if (!IsAuthorizedEmployee(employeeId, "add"))
                return Content(HttpStatusCode.Forbidden, new { success = false, message = "You are not authorised to view Asset Allotment details." });

            try
            {
                int clientId = ResolveClientId(employeeId);
                if (clientId <= 0) return NotFound();

                var assetDal = new clsAssetRegister();
                var pendingRequests = assetDal.getApprovedAssetInformationRequestList(clientId);
                bool requestIsPending = pendingRequests != null &&
                    pendingRequests.Any(x => x.AssetRequestID == assetRequestId);
                if (!requestIsPending)
                    return Content(HttpStatusCode.NotFound, new { success = false, message = "The selected Asset Request is not available in the approved request list for this client." });

                var master = assetDal.getAssetMasterInfoOfSelectedAssetRequest(assetRequestId);
                if (master == null || master.AssetRequestID != assetRequestId)
                    return NotFound();

                var allocations = assetDal.getAssetInformationOfAnAssetRequest(assetRequestId);
                string photoBase64 = null;
                try
                {
                    var photo = new clsPhotoMas().getEmployeePhoto(master.EmpID);
                    if (photo != null && photo.EmpPhoto != null && photo.EmpPhoto.Length > 0)
                        photoBase64 = Convert.ToBase64String(photo.EmpPhoto);
                }
                catch
                {
                    // A missing employee photo must not prevent Asset Allotment.
                }

                return Ok(new
                {
                    success = true,
                    master,
                    allocations,
                    employeePhotoBase64 = photoBase64
                });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "Unable to load the selected Asset Request.", detail = ex.Message });
            }
        }

        public sealed class AssetAllotmentSaveModel
        {
            public int AssetRequestId { get; set; }
            public System.Collections.Generic.List<AssetAllotmentSaveItem> Items { get; set; }
        }

        public sealed class AssetAllotmentSaveItem
        {
            public int EmpAssetAllocationId { get; set; }
            public int AssetId { get; set; }
            public int AssetRequestId { get; set; }
            public decimal AssetRequestQty { get; set; }
            public int CurrentAssetStatusId { get; set; }
            public string CurrentAssetStatusName { get; set; }
            public DateTime IssueDate { get; set; }
            public string IssueRemarks { get; set; }
        }

        [HttpPost, Route("save/{employeeId:int}")]
        public IHttpActionResult Save(int employeeId, [FromBody] AssetAllotmentSaveModel model)
        {
            if (employeeId <= 0) return BadRequest("A valid employee identity is required.");
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The request is not authorised." });

            string permission = new clsLogin().ValidateUserRolesAndResponsibilitiesInfo(employeeId, "");
            if (!String.Equals(permission, "Success", StringComparison.OrdinalIgnoreCase))
                return Content(HttpStatusCode.Forbidden, new { success = false, message = permission });

            if (model == null || model.AssetRequestId <= 0 || model.Items == null || model.Items.Count == 0)
                return BadRequest("Select an approved Asset Request with at least one allocation row.");

            try
            {
                int clientId = ResolveClientId(employeeId);
                if (clientId <= 0) return NotFound();

                var assetDal = new clsAssetRegister();
                var pendingRequests = assetDal.getApprovedAssetInformationRequestList(clientId);
                bool requestIsPending = pendingRequests != null &&
                    pendingRequests.Any(x => x.AssetRequestID == model.AssetRequestId);
                if (!requestIsPending)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "This Asset Request is no longer available for allotment. Refresh the request list." });

                var currentAllocations = assetDal.getAssetInformationOfAnAssetRequest(model.AssetRequestId);
                var allowedIds = new System.Collections.Generic.HashSet<int>(
                    currentAllocations.Select(x => x.EmpAssetAllocationID));

                foreach (var item in model.Items)
                {
                    if (item.EmpAssetAllocationId <= 0 || !allowedIds.Contains(item.EmpAssetAllocationId) ||
                        item.AssetId <= 0 || item.AssetRequestId != model.AssetRequestId ||
                        item.CurrentAssetStatusId <= 0 || item.IssueDate == DateTime.MinValue ||
                        item.IssueDate.Date > DateTime.Today)
                        return BadRequest("One or more allocation rows contain invalid or altered values. Reload the request and try again.");
                }

                var statuses = assetDal.GetCurrentAssetStatus();
                var statusLookup = statuses.ToDictionary(x => x.CurrentAssetStatusID, x => x.CurrentAssetStatusName);

                int lastUpdatedId = 0;
                foreach (var item in model.Items)
                {
                    if (!statusLookup.ContainsKey(item.CurrentAssetStatusId))
                        return BadRequest("An invalid Asset Status was selected.");

                    string statusName = statusLookup[item.CurrentAssetStatusId];
                    string inventoryStatus = "Asset" + statusName.Replace(" ", "").ToLowerInvariant();
                    string issueRemarks = String.IsNullOrWhiteSpace(item.IssueRemarks) ? "N/A" : item.IssueRemarks.Trim();

                    // Retain the desktop workflow's existing DAL call and parameter mapping.
                    lastUpdatedId = assetDal.UpdatgeEmployeeAssetAllocationInfo(
                        item.EmpAssetAllocationId,
                        item.AssetId,
                        item.IssueDate.Date,
                        statusName,
                        employeeId,
                        issueRemarks,
                        item.CurrentAssetStatusId,
                        model.AssetRequestId);

                    if (lastUpdatedId <= 0)
                        return Content(HttpStatusCode.InternalServerError, new
                        {
                            success = false,
                            message = "An allocation row could not be updated. Earlier rows, if any, may already have been saved."
                        });

                    assetDal.UpdateAssetInventoryCounters(item.AssetId, inventoryStatus, item.AssetRequestQty);
                }

                if (lastUpdatedId > 0)
                    new clsEmpAssetAllocationInfo().UpdateAssetAllotmentStatus(model.AssetRequestId, true);

                return Ok(new { success = true, message = "Asset allotment details saved successfully." });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "Unable to save Asset Allotment details.", detail = ex.Message });
            }
        }
    }
}

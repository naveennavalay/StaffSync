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
    [RoutePrefix("api/asset-category-list-master-data-management")]
    public sealed class AssetCategoryListMasterDataManagementController : ApiController
    {
        [HttpGet, Route("list/{adminEmployeeId:int}")]
        public IHttpActionResult GetList(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Asset Category request is not authorised.");
            if (adminEmployeeId <= 0) return BadRequest("A valid administrator identity is required.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Client information could not be resolved." });
                var dal = new clsAssetsCategory();
                var items = dal.GetAllAssetsCategoryList(clientId) ?? new List<AssetsCategory>();

                // Count each category once when at least one non-deleted asset references it.
                // Asset status is not filtered, so inactive assets also count as references.
                var referencedCategoryIds = new HashSet<int>(
                    new clsAssetsInfo().GetReferencedAssetCategoryIds(clientId) ?? new List<int>());

                int referencedActiveCategories = items.Count(x =>
                    x.IsActive && !x.IsDeleted && referencedCategoryIds.Contains(x.AssetCatMasID));
                int referencedInactiveCategories = items.Count(x =>
                    !x.IsActive && !x.IsDeleted && referencedCategoryIds.Contains(x.AssetCatMasID));

                // Build the parent selector from the same tenant-scoped list so an existing
                // inactive parent remains selectable while editing a category.
                var parentItems = items.Where(x => x.AssetCatMasID != 1)
                    .Select(x => new { id = x.AssetCatMasID, name = x.AssetName }).ToList();

                return Ok(new
                {
                    success = true,
                    items,
                    parentItems,
                    totalCategories = items.Count,
                    activeCategories = items.Count(x => x.IsActive),
                    inactiveCategories = items.Count(x => !x.IsActive),
                    parentCategories = items.Count(x => x.ParentAssetCatMasID == 1),
                    referencedActiveCategories,
                    referencedInactiveCategories
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Asset Category list retrieval failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Asset Category information could not be retrieved." });
            }
        }

        [HttpPost, Route("create/{adminEmployeeId:int}")]
        public IHttpActionResult Create(int adminEmployeeId, AssetCategoryRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Asset Category creation request is not authorised.");
            if (adminEmployeeId <= 0 || input == null) return BadRequest("Valid administrator and category details are required.");
            string name = (input.AssetName ?? String.Empty).Trim();
            string description = (input.AssetDescription ?? String.Empty).Trim();
            if (String.IsNullOrWhiteSpace(name) || String.IsNullOrWhiteSpace(description)) return BadRequest("Category Name and Category Description are required.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Client information could not be resolved." });
                var dal = new clsAssetsCategory();
                if (dal.AssetCategoryNameExists(name, clientId)) return Content(HttpStatusCode.Conflict, new { success = false, message = "An Asset Category with this name already exists." });
                int parentId = input.ParentAssetCatMasID <= 0 ? 1 : input.ParentAssetCatMasID;
                if (parentId != 1)
                {
                    var parent = dal.GetAssetCategoryInfoForWeb(parentId, clientId);
                    if (parent == null || parent.AssetCatMasID == parentId && parent.IsDeleted) return BadRequest("Select a valid parent category.");
                }
                int id = dal.InsertAssetCategoryInfo(String.Empty, name, description, input.AssetNote ?? String.Empty, parentId, input.IsActive, false, clientId);
                if (id <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "The Asset Category record could not be created." });
                var saved = dal.GetAssetCategoryInfoForWeb(id, clientId);
                if (saved == null) return Content(HttpStatusCode.Conflict, new { success = false, message = "Category was inserted but could not be read back. Refresh before retrying." });
                return Ok(new { success = true, message = "Asset Category created successfully.", item = saved });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Asset Category creation failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The Asset Category could not be created. Verify the details and try again." });
            }
        }

        [HttpPost, Route("update/{adminEmployeeId:int}")]
        public IHttpActionResult Update(int adminEmployeeId, AssetCategoryRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Asset Category update request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.AssetCatMasID <= 0) return BadRequest("A valid Asset Category is required.");
            string name = (input.AssetName ?? String.Empty).Trim();
            string description = (input.AssetDescription ?? String.Empty).Trim();
            if (String.IsNullOrWhiteSpace(name) || String.IsNullOrWhiteSpace(description)) return BadRequest("Category Name and Category Description are required.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0) return NotFound();
                var dal = new clsAssetsCategory();
                var current = dal.GetAssetCategoryInfoForWeb(input.AssetCatMasID, clientId);
                if (current == null) return NotFound();
                if (dal.AssetCategoryNameExists(name, clientId, input.AssetCatMasID)) return Content(HttpStatusCode.Conflict, new { success = false, message = "Another Asset Category already uses this name." });
                int parentId = input.ParentAssetCatMasID <= 0 ? 1 : input.ParentAssetCatMasID;
                if (parentId == input.AssetCatMasID) return BadRequest("A category cannot be its own parent.");
                if (parentId != 1 && dal.GetAssetCategoryInfoForWeb(parentId, clientId) == null) return BadRequest("Select a valid parent category.");
                int affected = dal.UpdateAssetCategoryInfo(current.AssetCatMasID, current.AssetCode, name, description, current.AssetNote ?? String.Empty, parentId, current.IsActive, current.IsDeleted, clientId);
                if (affected <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "The Asset Category was not updated." });
                var saved = dal.getAssetsCategoryInfo(current.AssetCatMasID, clientId);
                if (saved == null) return Content(HttpStatusCode.Conflict, new { success = false, message = "Category update was submitted but read-back failed." });
                return Ok(new { success = true, message = "Asset Category updated successfully.", item = saved });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Asset Category update failed for {0}: {1}", input.AssetCatMasID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The Asset Category could not be updated." });
            }
        }

        [HttpPost, Route("status/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateStatus(int adminEmployeeId, AssetCategoryStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Asset Category status request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.AssetCatMasID <= 0) return BadRequest("A valid Asset Category is required.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0) return NotFound();
                var dal = new clsAssetsCategory();
                var current = dal.GetAssetCategoryInfoForWeb(input.AssetCatMasID, clientId);
                if (current == null) return NotFound();
                int affected = dal.UpdateAssetCategoryInfo(current.AssetCatMasID, current.AssetCode, current.AssetName, current.AssetDescription, current.AssetNote, current.ParentAssetCatMasID, input.IsActive, current.IsDeleted, clientId);
                if (affected <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Asset Category status could not be updated." });
                return Ok(new { success = true, message = input.IsActive ? "Asset Category enabled successfully." : "Asset Category disabled successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Asset Category status update failed for {0}: {1}", input.AssetCatMasID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Asset Category status could not be updated." });
            }
        }

        [HttpPost, Route("delete/{adminEmployeeId:int}")]
        public IHttpActionResult Delete(int adminEmployeeId, AssetCategoryIdRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Asset Category delete request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.AssetCatMasID <= 0) return BadRequest("A valid Asset Category is required.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0) return NotFound();
                var dal = new clsAssetsCategory();
                var current = dal.GetAssetCategoryInfoForWeb(input.AssetCatMasID, clientId);
                if (current == null) return NotFound();
                if (current.AssetCatMasID == 1)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The root category cannot be deleted." });
                // A category with child categories cannot be deleted; this prevents orphaning ParentAssetCatMasID references.
                if ((dal.GetAllAssetsCategoryList(clientId) ?? new List<AssetsCategory>()).Any(x => x.ParentAssetCatMasID == current.AssetCatMasID))
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "This category has child categories. Reassign or delete those categories before deleting this record." });
                int affected = dal.DeleteAssetCategoryInfo(current.AssetCatMasID);
                if (affected <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "The Asset Category could not be deleted." });
                return Ok(new { success = true, message = "Asset Category deleted successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Asset Category delete failed for {0}: {1}", input.AssetCatMasID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The Asset Category could not be deleted. Check whether assets reference this category." });
            }
        }

        public sealed class AssetCategoryRequest
        {
            public int AssetCatMasID { get; set; }
            public string AssetName { get; set; }
            public string AssetDescription { get; set; }
            public string AssetNote { get; set; }
            public int ParentAssetCatMasID { get; set; }
            public bool IsActive { get; set; }
        }
        public sealed class AssetCategoryStatusRequest { public int AssetCatMasID { get; set; } public bool IsActive { get; set; } }
        public sealed class AssetCategoryIdRequest { public int AssetCatMasID { get; set; } }

        private IHttpActionResult UnauthorizedResult(string message)
            => Content(HttpStatusCode.Unauthorized, new { success = false, message });

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key") ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (String.IsNullOrWhiteSpace(configuredKey) || configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" || String.IsNullOrWhiteSpace(suppliedKey)) return false;
            using (var sha = SHA256.Create())
            {
                byte[] a = sha.ComputeHash(Encoding.UTF8.GetBytes(configuredKey));
                byte[] b = sha.ComputeHash(Encoding.UTF8.GetBytes(suppliedKey));
                int diff = a.Length ^ b.Length;
                for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
                return diff == 0;
            }
        }
    }
}

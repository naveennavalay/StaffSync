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
    [RoutePrefix("api/assets-list-master-data-management")]
    public sealed class AssetsListMasterDataManagementController : ApiController
    {
        [HttpGet, Route("list/{adminEmployeeId:int}")]
        public IHttpActionResult GetList(int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Assets request is not authorised.");
            if (adminEmployeeId <= 0) return BadRequest("A valid administrator identity is required.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Client information could not be resolved." });
                var assets = new clsAssetsInfo().GetAssetsInfoListForWeb(clientId) ?? new List<AssetInfoListing>();
                var categoryDal = new clsAssetsCategory();
                DataTable categories = categoryDal.getAssetsCategoryNamesList(clientId);
                DataTable recoveryTypes = categoryDal.getRecoveryTypeNamesList();
                DataTable statuses = categoryDal.getCurrentStatusNamesList();
                return Ok(new
                {
                    success = true,
                    items = assets,
                    categories,
                    recoveryTypes,
                    statuses,
                    totalAssets = assets.Count,
                    activeAssets = assets.Count(x => x.IsActive),
                    inactiveAssets = assets.Count(x => !x.IsActive)
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Assets list retrieval failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Asset information could not be retrieved." });
            }
        }

        [HttpGet, Route("details/{assetId:int}/{adminEmployeeId:int}")]
        public IHttpActionResult Details(int assetId, int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Assets request is not authorised.");
            if (assetId <= 0 || adminEmployeeId <= 0) return BadRequest("A valid Asset is required.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                var dal = new clsAssetsInfo();
                var listItem = (dal.GetAssetsInfoListForWeb(clientId) ?? new List<AssetInfoListing>()).FirstOrDefault(x => x.AssetID == assetId);
                if (listItem == null) return NotFound();
                return Ok(new { success = true, asset = dal.getAssetInfo(assetId), moreInfo = dal.getAssetMoreInfo(assetId) });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Asset detail retrieval failed for {0}: {1}", assetId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Asset details could not be retrieved." });
            }
        }

        [HttpPost, Route("save/{adminEmployeeId:int}")]
        public IHttpActionResult Save(int adminEmployeeId, AssetSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Assets save request is not authorised.");
            if (adminEmployeeId <= 0 || input == null) return BadRequest("Valid administrator and asset details are required.");
            if (String.IsNullOrWhiteSpace(input.AssetName)) return BadRequest("Asset Name is required.");
            if (input.AssetCatMasID <= 0 || input.CurrentAssetStatusID <= 0 || input.RecoveryTypeID <= 0) return BadRequest("Select an Asset Category, Current Status and Recovery Type.");
            if (input.AssetID <= 0 && (input.TotalQuantity < 0 || input.OutstandingQuantity < 0 || input.OutstandingQuantity > input.TotalQuantity)) return BadRequest("Enter valid asset quantities. Outstanding Quantity cannot exceed Total Quantity.");
            DateTime blankDate = new DateTime(1999, 12, 31);
            if (input.PurchaseDate.Date == blankDate) return BadRequest("Purchase Date is required.");
            // Optional asset dates may be blank. When supplied, each must be later than Purchase Date.
            DateTime?[] optionalDates = { input.WarrantyStartDate, input.WarrantyEndDate, input.LastServiceDate, input.NextServiceDate };
            string[] optionalDateNames = { "Warranty Start Date", "Warranty End Date", "Last Service Date", "Next Service Date" };
            for (int i = 0; i < optionalDates.Length; i++)
            {
                DateTime value = optionalDates[i].Value;
                if (value.Date != blankDate && value.Date <= input.PurchaseDate.Date)
                    return BadRequest(optionalDateNames[i] + " must be later than Purchase Date, or left blank.");
            }
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Client information could not be resolved." });
                var categoryDal = new clsAssetsCategory();
                var category = categoryDal.getAssetsCategoryInfo(input.AssetCatMasID, clientId);
                if (category == null || category.IsDeleted) return BadRequest("Select a valid Asset Category.");
                var assetDal = new clsAssetsInfo();
                int assetId;
                if (input.AssetID <= 0)
                {
                    assetId = assetDal.InsertAssetInfo(String.Empty, input.AssetName.Trim(), input.AssetDescription ?? String.Empty,
                        input.IsActive, false, input.AssetCatMasID, input.IsRecoverable, input.IsRequireReturn,
                        input.IsCriticalAsset, input.RecoveryTypeID, input.AffectsPayroll, input.PayrollImpact ?? String.Empty,
                        0, input.CurrentAssetStatusID, input.TotalQuantity, input.OutstandingQuantity);
                    if (assetId <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "The Asset record could not be created." });
                    int registerId = new clsAssetRegister().InsertAssetRegisterInfo(assetId, DateTime.Today, 0,
                        input.TotalQuantity, 0, input.TotalQuantity, "Cr", "By Opening", 0);
                    if (registerId <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Asset was created but opening register entry failed. Please contact support before retrying." });
                    int moreId = assetDal.InsertAssetMoreInfo(assetId, input.SerialNumber ?? "", input.ModelNumber ?? "",
                        input.ManufacturerInfo ?? "", "", input.PurchaseDate, 0, input.VendorName ?? "",
                        input.InvoiceNumber ?? "", "", input.HasWarranty, input.WarrantyStartDate,
                        input.WarrantyEndDate, input.LastServiceDate, input.NextServiceDate);
                    if (moreId <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Asset and opening balance were created, but additional details could not be saved. Please contact support before retrying." });
                }
                else
                {
                    var existing = assetDal.getAssetInfo(input.AssetID);
                    var tenantItem = (assetDal.GetAssetsInfoListForWeb(clientId) ?? new List<AssetInfoListing>()).FirstOrDefault(x => x.AssetID == input.AssetID);
                    if (existing == null || existing.AssetID <= 0 || tenantItem == null) return NotFound();
                    assetId = assetDal.UpdateAssetInfo(input.AssetID, existing.AssetCode, input.AssetName.Trim(),
                        input.AssetDescription ?? String.Empty, input.IsActive, false, input.AssetCatMasID,
                        input.IsRecoverable, input.IsRequireReturn, input.IsCriticalAsset, input.RecoveryTypeID,
                        input.AffectsPayroll, input.PayrollImpact ?? String.Empty, existing.PayrollHeaderID, input.CurrentAssetStatusID);
                    if (assetId <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "The Asset record could not be updated." });
                    var more = assetDal.getAssetMoreInfo(assetId);
                    int moreAffected;
                    if (more != null && more.AssetMasMoreDetID > 0)
                        moreAffected = assetDal.UpdateAssetMoreInfo(more.AssetMasMoreDetID, assetId, input.SerialNumber ?? "", input.ModelNumber ?? "",
                            input.ManufacturerInfo ?? "", "", input.PurchaseDate, 0, input.VendorName ?? "",
                            input.InvoiceNumber ?? "", "", input.HasWarranty, input.WarrantyStartDate,
                            input.WarrantyEndDate, input.LastServiceDate, input.NextServiceDate);
                    else
                        moreAffected = assetDal.InsertAssetMoreInfo(assetId, input.SerialNumber ?? "", input.ModelNumber ?? "",
                            input.ManufacturerInfo ?? "", "", input.PurchaseDate, 0, input.VendorName ?? "",
                            input.InvoiceNumber ?? "", "", input.HasWarranty, input.WarrantyStartDate,
                            input.WarrantyEndDate, input.LastServiceDate, input.NextServiceDate);
                    if (moreAffected <= 0)
                        return Content(HttpStatusCode.Conflict, new { success = false, message = "Asset master information was updated, but additional asset details could not be saved. Please refresh and verify before retrying." });
                    // Existing desktop UpdateAssetInfo does not update stock quantities.
                    // Web edit therefore preserves the stored quantities rather than silently changing stock.
                }
                var saved = assetDal.getAssetInfo(assetId);
                var savedMore = assetDal.getAssetMoreInfo(assetId);
                if (saved == null || saved.AssetID != assetId) return Content(HttpStatusCode.Conflict, new { success = false, message = "Save was submitted but asset read-back failed. Refresh before retrying." });
                return Ok(new { success = true, message = input.AssetID <= 0 ? "Asset created successfully." : "Asset updated successfully.", assetId, asset = saved, moreInfo = savedMore });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Asset save failed for administrator {0}: {1}", adminEmployeeId, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The Asset could not be saved. Verify the details and try again." });
            }
        }

        [HttpPost, Route("delete/{assetId:int}/{adminEmployeeId:int}")]
        public IHttpActionResult Delete(int assetId, int adminEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Assets delete request is not authorised.");
            if (assetId <= 0 || adminEmployeeId <= 0) return BadRequest("A valid Asset and administrator identity are required.");

            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Client information could not be resolved." });

                var assetDal = new clsAssetsInfo();
                var tenantItem = (assetDal.GetAssetsInfoListForWeb(clientId) ?? new List<AssetInfoListing>())
                    .FirstOrDefault(x => x.AssetID == assetId);
                if (tenantItem == null) return NotFound();

                int affected = assetDal.SoftDeleteAssetInfo(assetId);
                if (affected <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The Asset record could not be deleted." });

                // Confirm soft deletion: the asset is hidden from the active master list while its history remains intact.
                bool stillExists = (assetDal.GetAssetsInfoListForWeb(clientId) ?? new List<AssetInfoListing>())
                    .Any(x => x.AssetID == assetId);
                if (stillExists)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Delete was submitted but the Asset still exists. Refresh before retrying." });

                return Ok(new { success = true, message = "Asset deleted successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Asset delete failed for administrator {0}, asset {1}: {2}", adminEmployeeId, assetId, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "The Asset could not be deleted. It may be referenced by existing asset records." });
            }
        }

        [HttpPost, Route("status/{adminEmployeeId:int}")]
        public IHttpActionResult UpdateStatus(int adminEmployeeId, AssetStatusRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The Assets status request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.AssetID <= 0) return BadRequest("A valid Asset is required.");
            try
            {
                int clientId = new clsEmployeeMaster().GetEmployeeClientID(adminEmployeeId);
                var dal = new clsAssetsInfo();
                var item = (dal.GetAssetsInfoListForWeb(clientId) ?? new List<AssetInfoListing>()).FirstOrDefault(x => x.AssetID == input.AssetID);
                if (item == null) return NotFound();
                var current = dal.getAssetInfo(input.AssetID);
                int affected = dal.UpdateAssetInfo(current.AssetID, current.AssetCode, current.AssetName, current.AssetDescription,
                    input.IsActive, current.IsDeleted, current.AssetCatMasID, current.IsRecoverable, current.IsRequireReturn,
                    current.IsCriticalAsset, current.RecoveryTypeID, current.AffectsPayroll, current.PayrollImpact,
                    current.PayrollHeaderID, current.CurrentAssetStatusID);
                if (affected <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "Asset status could not be updated." });
                return Ok(new { success = true, message = input.IsActive ? "Asset enabled successfully." : "Asset disabled successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Asset status update failed for {0}: {1}", input.AssetID, ex);
                return Content(HttpStatusCode.Conflict, new { success = false, message = "Asset status could not be updated." });
            }
        }

        public sealed class AssetSaveRequest
        {
            public int AssetID { get; set; }
            public string AssetName { get; set; }
            public string AssetDescription { get; set; }
            public bool IsActive { get; set; }
            public int AssetCatMasID { get; set; }
            public bool IsRecoverable { get; set; }
            public bool IsRequireReturn { get; set; }
            public bool IsCriticalAsset { get; set; }
            public int RecoveryTypeID { get; set; }
            public bool AffectsPayroll { get; set; }
            public string PayrollImpact { get; set; }
            public int CurrentAssetStatusID { get; set; }
            public decimal TotalQuantity { get; set; }
            public decimal OutstandingQuantity { get; set; }
            public string SerialNumber { get; set; }
            public string ModelNumber { get; set; }
            public string ManufacturerInfo { get; set; }
            public string VendorName { get; set; }
            public DateTime PurchaseDate { get; set; }
            public string InvoiceNumber { get; set; }
            public bool HasWarranty { get; set; }
            public DateTime WarrantyStartDate { get; set; }
            public DateTime WarrantyEndDate { get; set; }
            public DateTime LastServiceDate { get; set; }
            public DateTime NextServiceDate { get; set; }
        }
        public sealed class AssetStatusRequest { public int AssetID { get; set; } public bool IsActive { get; set; } }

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

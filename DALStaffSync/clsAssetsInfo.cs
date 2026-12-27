using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace DALStaffSync
{
    public class clsAssetsInfo
    {
        dbStaffSync.clsAssetsInfo objAssetsInfo = new dbStaffSync.clsAssetsInfo();


        public AssetInfo getAssetInfo(int txtAssetInfoID)
        {
            return objAssetsInfo.getAssetInfo(txtAssetInfoID);
        }

        public AssetMoreInfo getAssetMoreInfo(int txtAssetInfoID)
        {
            return objAssetsInfo.getAssetMoreInfo(txtAssetInfoID);
        }

        public AssetRequestInfo getSelectedSpecificAssetRequetInfo(int txtAssetRequestID)
        {
            return objAssetsInfo.getSelectedSpecificAssetRequetInfo(txtAssetRequestID);
        }

        public List<int> GetReferencedAssetCategoryIds(int txtClientID)
        {
            return objAssetsInfo.GetReferencedAssetCategoryIds(txtClientID);
        }

        public List<AssetInfoListing> getAssetsInfoList(int txtClientID)
        {
            return objAssetsInfo.getAssetsInfoList(txtClientID);
        }

        //public AssetInfoListing getAssetInfo(int txtAssetInfoID, int txtClientID)
        //{
        //    return objAssetsInfo.getAssetInfo(txtAssetInfoID, txtClientID);
        //}

        public AssetInfoListing getAssetInfo(string txtAssetName, int txtClientID)
        {
            return objAssetsInfo.getAssetInfo(txtAssetName, txtClientID);
        }

        public List<AssetInfoListing> getAssetsInfoFilter(string txtAssetName, int txtClientID)
        {
            return objAssetsInfo.getAssetsInfoFilter(txtAssetName, txtClientID);
        }

        public List<AssetEditingList> getAssetsRequestList(int txtClientID)
        {
            return objAssetsInfo.getAssetsRequestList(txtClientID);
        }

        public int GetAssetInfoByName(string AssetName)
        {
            return objAssetsInfo.GetAssetInfoByName(AssetName);
        }

        public SelectedAssetInfo getSelectedAssetInfo(int AssetID)
        {
            return objAssetsInfo.getSelectedAssetInfo(AssetID);
        }

        public int InsertAssetInfo(string txtAssetCode, string txtAssetName, string txtAssetDescription, bool IsActive, bool IsDeleted, int AssetCatMasID, bool IsRecoverable, bool IsRequireReturn, bool IsCriticalAsset, int RecoveryTypeID, bool AffectsPayroll, string PayrollImpact, int PayrollHeaderID, int CurrentAssetStatusID, decimal TotalQuantity, decimal OutstandingQuantity)
        {
            return objAssetsInfo.InsertAssetInfo(txtAssetCode, txtAssetName, txtAssetDescription, IsActive, IsDeleted, AssetCatMasID, IsRecoverable, IsRequireReturn, IsCriticalAsset, RecoveryTypeID, AffectsPayroll, PayrollImpact, PayrollHeaderID, CurrentAssetStatusID, TotalQuantity, OutstandingQuantity);
        }

        public int UpdateAssetInfo(int AssetID, string txtAssetCode, string txtAssetName, string txtAssetDescription, bool IsActive, bool IsDeleted, int txtAssetCatMasID, bool IsRecoverable, bool IsRequireReturn, bool IsCriticalAsset, int RecoveryTypeID, bool AffectsPayroll, string txtPayrollImpact, int PayrollHeaderID, int CurrentAssetStatusID)
        {
            return objAssetsInfo.UpdateAssetInfo(AssetID, txtAssetCode, txtAssetName, txtAssetDescription, IsActive, IsDeleted, txtAssetCatMasID, IsRecoverable, IsRequireReturn, IsCriticalAsset, RecoveryTypeID, AffectsPayroll, txtPayrollImpact, PayrollHeaderID, CurrentAssetStatusID);
        }

        public int UpdateAssetRegisterBalanceInfo(int txtAssetID, decimal OutstandingQuantity)
        {
            return objAssetsInfo.UpdateAssetRegisterBalanceInfo(txtAssetID, OutstandingQuantity);
        }


        public int DeleteAssetInfo(int AssetID)
        {
            return objAssetsInfo.DeleteAssetInfo(AssetID);
        }

        public int SoftDeleteAssetInfo(int assetID)
        {
            return objAssetsInfo.SoftDeleteAssetInfo(assetID);
        }

        public int InsertAssetMoreInfo(int AssetID, string txtSerialNumber, string txtModelNumber, string txtManufacturerInfo, string txtAssetTag, DateTime dtPurchaseDate, decimal txtPurchaseValue, string txtVendorName, string txtInvoiceNumber, string txtLocation, bool HasWarranty, DateTime dtWarrantyStartDate, DateTime dtWarrantyEndDate, DateTime dtLastServiceDate, DateTime dtNextServiceDate)
        {
            return objAssetsInfo.InsertAssetMoreInfo(AssetID, txtSerialNumber, txtModelNumber, txtManufacturerInfo, txtAssetTag, dtPurchaseDate, txtPurchaseValue, txtVendorName, txtInvoiceNumber, txtLocation, HasWarranty, dtWarrantyStartDate, dtWarrantyEndDate, dtLastServiceDate, dtNextServiceDate);
        }

        public int UpdateAssetMoreInfo(int AssetMasMoreDetID, int AssetID, string txtSerialNumber, string txtModelNumber, string txtManufacturerInfo, string txtAssetTag, DateTime dtPurchaseDate, decimal txtPurchaseValue, string txtVendorName, string txtInvoiceNumber, string txtLocation, bool HasWarranty, DateTime dtWarrantyStartDate, DateTime dtWarrantyEndDate, DateTime dtLastServiceDate, DateTime dtNextServiceDate)
        {
            return objAssetsInfo.UpdateAssetMoreInfo(AssetMasMoreDetID, AssetID, txtSerialNumber, txtModelNumber, txtManufacturerInfo, "", dtPurchaseDate, 0, txtVendorName, txtInvoiceNumber, "", HasWarranty, dtWarrantyStartDate, dtWarrantyEndDate, dtLastServiceDate, dtNextServiceDate);
        }

        public int DeleteAssetMoreInfo(int AssetID)
        {
            return objAssetsInfo.DeleteAssetMoreInfo(AssetID);
        }

        public int InsertAssetRequestInfo(string txtAssetRequestCode, bool IsActive, bool IsDeleted, int txtPersonalInfoID, int AssetRequestByID, DateTime dtAssetRequestDate, string txtAssetRequestComments, bool AssetRequestByStatus, DateTime dtRequestedDate, int txtRequestedTo, bool RequestedToStatus, string txtRequestedToComments, bool AssetRequestStatus)
        {
            return objAssetsInfo.InsertAssetRequestInfo(txtAssetRequestCode, IsActive, IsDeleted, txtPersonalInfoID, AssetRequestByID, dtAssetRequestDate, txtAssetRequestComments, AssetRequestByStatus, dtRequestedDate, txtRequestedTo, RequestedToStatus, txtRequestedToComments, AssetRequestStatus);
        }

        public int InsertAssetRequestDetailInfo(int AssetRequestID, int AssetID, decimal AssetRequestQty, int AssetRequestByID, DateTime AssetRequestDate, string AssetRequestComments, bool AssetRequestByStatus, DateTime RequestedDate, int RequestedTo, bool RequestedToStatus, string RequestedToComments, bool AssetRequestStatus)
        {
            return objAssetsInfo.InsertAssetRequestDetailInfo(AssetRequestID, AssetID, AssetRequestQty, AssetRequestByID, AssetRequestDate, AssetRequestComments, AssetRequestByStatus, RequestedDate, RequestedTo, RequestedToStatus, RequestedToComments, AssetRequestStatus);
        }

        public int UpdateAssetRequestInfo(int AssetRequestID, int AssetID, bool IsActive, bool IsDeleted, int txtAssetRequestByID, DateTime dtAssetRequestDate, string txtAssetRequestComments, bool AssetRequestByStatus, DateTime dtRequestedDate, int txtRequestedTo, bool RequestedToStatus, string txtRequestedToComments, bool AssetRequestStatus)
        {
            return objAssetsInfo.UpdateAssetRequestInfo(AssetRequestID, AssetID, IsActive, IsDeleted, txtAssetRequestByID, dtAssetRequestDate, txtAssetRequestComments, AssetRequestByStatus, dtAssetRequestDate, txtRequestedTo, false, txtRequestedToComments, false);
        }

        public int DeleteAssetRequestInfo(int AssetRequestID)
        {
            return objAssetsInfo.DeleteAssetRequestInfo(AssetRequestID);
        }

        public int UpdateAssetRequestFirstApprover(int AssetRequestID, string FirstApproverStatus)
        {
            return objAssetsInfo.UpdateAssetRequestFirstApprover(AssetRequestID, FirstApproverStatus);
        }

        public int UpdateAssetRequestSecondApprover(int AssetRequestID, string SecondApproverStatus)
        {
            return objAssetsInfo.UpdateAssetRequestSecondApprover(AssetRequestID, SecondApproverStatus);
        }

        // WebStaffSync-only list; includes inactive assets while preserving desktop list behavior.
        public List<AssetInfoListing> GetAssetsInfoListForWeb(int clientId)
        {
            return objAssetsInfo.GetAssetsInfoListForWeb(clientId);
        }

    }


}

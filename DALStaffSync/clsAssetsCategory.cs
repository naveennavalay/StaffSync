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
    public class clsAssetsCategory
    {
        dbStaffSync.clsAssetsCategory objAssetsCategory = new dbStaffSync.clsAssetsCategory();


        public DataTable getAssetsCategoryNamesList(int txtClientID)
        {
            return objAssetsCategory.getAssetsCategoryNamesList(txtClientID);
        }

        public DataTable getRecoveryTypeNamesList()
        {
            return objAssetsCategory.getRecoveryTypeNamesList();
        }

        public DataTable getCurrentStatusNamesList()
        {
            return objAssetsCategory.getCurrentStatusNamesList();
        }

        public List<AssetsCategory> getAssetsCategoryList(int txtClientID)
        {
            return objAssetsCategory.getAssetsCategoryList(txtClientID);
        }

        // WebStaffSync: returns active and inactive categories for the master-data list.
        // Existing getAssetsCategoryList() remains unchanged for desktop callers.
        public List<AssetsCategory> GetAllAssetsCategoryList(int txtClientID)
        {
            return objAssetsCategory.GetAllAssetsCategoryList(txtClientID);
        }

        public AssetsCategory getAssetsCategoryInfo(int txtAssetCatMasID, int txtClientID)
        {
            return objAssetsCategory.getAssetsCategoryInfo(txtAssetCatMasID, txtClientID);
        }

        // WebStaffSync: read a category by ID, including inactive records.
        // Kept separate so the existing desktop lookup behaviour is unchanged.
        public AssetsCategory GetAssetCategoryInfoForWeb(int txtAssetCatMasID, int txtClientID)
        {
            return objAssetsCategory.GetAssetCategoryInfoForWeb(txtAssetCatMasID, txtClientID);
        }

        public AssetsCategory getAssetsCategoryInfo(string txtAssetName, int txtClientID)
        {
            return objAssetsCategory.getAssetsCategoryInfo(txtAssetName, txtClientID);
        }

        public List<AssetsCategory> getAssetsCategoryInfoFilter(string txtAssetName, int txtClientID)
        {
            return objAssetsCategory.getAssetsCategoryInfoFilter(txtAssetName, txtClientID);
        }

        public int GetAssetsCategoryInfoByName(string AssetName)
        {
            int AssetCatMasID = 0;

            AssetCatMasID = objAssetsCategory.GetAssetsCategoryInfoByName(AssetName);

            return AssetCatMasID;
        }

        public bool AssetCategoryNameExists(string assetName, int clientId, int excludeAssetCatMasID = 0)
        {
            string categoryName = (assetName ?? String.Empty).Trim();
            if (String.IsNullOrWhiteSpace(categoryName))
                return false;

            // Check the complete tenant-scoped category list rather than a single
            // name lookup. This excludes the record being edited while still
            // detecting another category with the same name.
            var categories = objAssetsCategory.GetAllAssetsCategoryList(clientId);

            return categories != null && categories.Any(x =>
                x.AssetCatMasID != excludeAssetCatMasID &&
                !String.IsNullOrWhiteSpace(x.AssetName) &&
                String.Equals(x.AssetName.Trim(), categoryName, StringComparison.OrdinalIgnoreCase));
        }

        public int InsertAssetCategoryInfo(string txtAssetCode, string txtAssetName, string txtAssetDescription, string txtAssetNote, int ParentAssetCatMasID, bool IsActive, bool IsDeleted, int txtClientID)
        {
            int affectedRows = 0;

            affectedRows = objAssetsCategory.InsertAssetCategoryInfo(txtAssetCode, txtAssetName, txtAssetDescription, txtAssetNote, ParentAssetCatMasID, IsActive, IsDeleted, txtClientID);

            return affectedRows;
        }

        public int UpdateAssetCategoryInfo(int intAssetCatMasID, string txtAssetCode, string txtAssetName, string txtAssetDescription, string txtAssetNote, int ParentAssetCatMasID, bool IsActive, bool IsDeleted, int txtClientID)
        {
            int affectedRows = 0;

            affectedRows = objAssetsCategory.UpdateAssetCategoryInfo(intAssetCatMasID, txtAssetCode, txtAssetName,txtAssetDescription, txtAssetNote, ParentAssetCatMasID, IsActive, IsDeleted, txtClientID);

            return affectedRows;
        }

        public int DeleteAssetCategoryInfo(int intAssetCatMasID)
        {
            int affectedRows = 0;

            affectedRows = objAssetsCategory.DeleteAssetCategoryInfo(intAssetCatMasID);

            return affectedRows;
        }
    }
}

using ModelStaffSync;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace dbStaffSync
{
    public class clsAssetsInfo
    {
        dbStaffSync dbStaffSync = new dbStaffSync();
        OleDbConnection conn = null;
        DataSet dtDataset;
        clsGenFunc objGenFunc = new clsGenFunc();

        public AssetInfo getAssetInfo(int txtAssetInfoID)
        {
            List<AssetInfo> objAssetInfoList = new List<AssetInfo>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " + 
                                        " AssetMas.AssetID, " + 
                                        " AssetMas.AssetCode, " + 
                                        " AssetMas.AssetName, " + 
                                        " AssetMas.AssetDescription, " + 
                                        " AssetMas.IsActive, " + 
                                        " AssetMas.IsDeleted, " + 
                                        " AssetMas.AssetCatMasID, " + 
                                        " AssetMas.IsRecoverable, " + 
                                        " AssetMas.IsRequireReturn, " + 
                                        " AssetMas.IsCriticalAsset, " + 
                                        " AssetMas.RecoveryTypeID, " + 
                                        " AssetMas.AffectsPayroll, " + 
                                        " AssetMas.PayrollImpact, " + 
                                        " AssetMas.PayrollHeaderID, " + 
                                        " AssetMas.CurrentAssetStatusID " + 
                                    " FROM " + 
                                        " AssetMas " + 
                                    " WHERE " + 
                                        " AssetMas.AssetID = " + txtAssetInfoID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAssetInfoList = JsonConvert.DeserializeObject<List<AssetInfo>>(DataTableToJSon);
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            if (objAssetInfoList.Count > 0)
                return objAssetInfoList[0];
            else
                return new AssetInfo();
        }

        public AssetMoreInfo getAssetMoreInfo(int txtAssetInfoID)
        {
            List<AssetMoreInfo> objAssetMoreInfo = new List<AssetMoreInfo>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " + 
                                        " AssetMasMoreDetails.AssetMasMoreDetID, " + 
                                        " AssetMasMoreDetails.AssetID, " + 
                                        " AssetMasMoreDetails.SerialNumber, " + 
                                        " AssetMasMoreDetails.ModelNumber, " + 
                                        " AssetMasMoreDetails.ManufacturerInfo, " + 
                                        " AssetMasMoreDetails.AssetTag, " + 
                                        " AssetMasMoreDetails.PurchaseDate, " + 
                                        " AssetMasMoreDetails.PurchaseValue, " + 
                                        " AssetMasMoreDetails.VendorName, " + 
                                        " AssetMasMoreDetails.InvoiceNumber, " + 
                                        " AssetMasMoreDetails.Location, " + 
                                        " AssetMasMoreDetails.WarrantyStartDate, " + 
                                        " AssetMasMoreDetails.WarrantyEndDate, " + 
                                        " AssetMasMoreDetails.HasWarranty, " + 
                                        " AssetMasMoreDetails.LastServiceDate, " + 
                                        " AssetMasMoreDetails.NextServiceDate " + 
                                    " FROM " + 
                                        " AssetMasMoreDetails " + 
                                    " WHERE " + 
                                        " AssetMasMoreDetails.AssetID = " + txtAssetInfoID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAssetMoreInfo = JsonConvert.DeserializeObject<List<AssetMoreInfo>>(DataTableToJSon);
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            if (objAssetMoreInfo.Count > 0)
                return objAssetMoreInfo[0];
            else
                return new AssetMoreInfo();
        }

        public AssetRequestInfo getSelectedSpecificAssetRequetInfo(int txtAssetRequestID)
        {
            List<AssetRequestInfo> objAssetRequestInfo = new List<AssetRequestInfo>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " + 
                                        " EmpAssetRequest.AssetRequestID, " +
                                        " EmpAssetRequest.AssetID, " +
                                        " EmpAssetRequest.AssetRequestByID, " +
                                        " EmpAssetRequest.RequestedTo, " +
                                        " EmpAssetRequest.AssetRequestDate, " + 
                                        " EmpAssetRequest.AssetRequestComments " +
                                    " FROM " +
                                        " EmpAssetRequest " +
                                    " WHERE " +
                                        " EmpAssetRequest.AssetRequestID = " + txtAssetRequestID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAssetRequestInfo = JsonConvert.DeserializeObject<List<AssetRequestInfo>>(DataTableToJSon);
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            if (objAssetRequestInfo.Count > 0)
                return objAssetRequestInfo[0];
            else
                return new AssetRequestInfo();
        }

        // Returns distinct Asset Category IDs referenced by non-deleted assets for the client.
        // Asset IsActive is intentionally not filtered: inactive assets still reference their category.
        public List<int> GetReferencedAssetCategoryIds(int txtClientID)
        {
            var categoryIds = new List<int>();

            try
            {
                conn = dbStaffSync.openDBConnection();

                const string strQuery = @"SELECT DISTINCT AssetMas.AssetCatMasID
                                          FROM AssetCategoryMas
                                          INNER JOIN AssetMas
                                              ON AssetCategoryMas.AssetCatMasID = AssetMas.AssetCatMasID
                                          WHERE AssetCategoryMas.ClientID = ?
                                            AND AssetCategoryMas.IsDeleted = False
                                            AND AssetMas.IsDeleted = False
                                            AND AssetMas.AssetCatMasID > 0";

                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = strQuery;
                    cmd.Parameters.Add("?", OleDbType.Integer).Value = txtClientID;

                    using (OleDbDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            if (reader[0] != DBNull.Value)
                                categoryIds.Add(Convert.ToInt32(reader[0]));
                        }
                    }
                }
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return categoryIds;
        }

        public List<AssetInfoListing> getAssetsInfoList(int txtClientID)
        {
            List<AssetInfoListing> objAssetInfoListingList = new List<AssetInfoListing>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " +
                                        " AssetMas.AssetID, " +
                                        " AssetMas.AssetCode, " +
                                        " AssetMas.AssetName, " +
                                        " AssetMas.AssetDescription, " + 
                                        " AssetMas.IsActive, " + 
                                        " AssetMas.IsDeleted, " +
                                        " AssetMas.AssetCatMasID, " + 
                                        " AssetMas.IsRecoverable, " + 
                                        " AssetMas.IsRequireReturn, " + 
                                        " AssetMas.IsCriticalAsset, " + 
                                        " AssetMas.RecoveryTypeID, " + 
                                        " AssetMas.AffectsPayroll, " + 
                                        " AssetMas.PayrollImpact, " + 
                                        " AssetMas.PayrollHeaderID, " + 
                                        " AssetMas.CurrentAssetStatusID, " +
                                        " AssetCategoryMas.AssetCode, " + 
                                        " AssetCategoryMas.AssetName, " + 
                                        " AssetCategoryMas.AssetDescription, " +
                                        " AssetCategoryMas.ParentAssetCatMasID, " + 
                                        " RecoveryTypeMas.RecoveryTypeCode, " + 
                                        " RecoveryTypeMas.RecoveryTypeName, " + 
                                        " RecoveryTypeMas.RecoveryTypeDescription, " + 
                                        " CurrentAssetStatus.CurrentAssetStatusCode, " + 
                                        " CurrentAssetStatus.CurrentAssetStatusName, " + 
                                        " CurrentAssetStatus.CurrentAssetDescription, " + 
                                        " AssetCategoryMas.ClientID " + 
                                    " FROM " + 
                                        " CurrentAssetStatus INNER JOIN (RecoveryTypeMas INNER JOIN ( AssetCategoryMas INNER JOIN AssetMas ON AssetCategoryMas.AssetCatMasID = AssetMas.AssetCatMasID) ON RecoveryTypeMas.RecoveryTypeID = AssetMas.RecoveryTypeID) ON CurrentAssetStatus.CurrentAssetStatusID = AssetMas.PayrollHeaderID " + 
                                    " WHERE " +
                                        " ( " + 
                                            " ((AssetMas.IsActive) = True) " + 
                                            " AND ((AssetMas.IsDeleted) = False) " + 
                                            " AND ((AssetCategoryMas.ClientID) = " + txtClientID + ") " + 
                                        " ) " + 
                                    " ORDER BY " + 
                                        " AssetMas.AssetID;";


                strQuery = "SELECT " +
                                " AssetMas.AssetID, " +
                                " AssetMas.AssetCode, " +
                                " AssetMas.AssetName, " +
                                " AssetMas.AssetDescription, " +
                                " AssetCategoryMas.AssetName AS AssetCategoryName, " +
                                " AssetCategoryMas.ParentAssetCatMasID, " +
                                " AssetMas.IsActive, " +
                                " AssetMas.IsDeleted, " +
                                " AssetMas.AssetCatMasID, " +
                                " AssetMas.IsRecoverable, " +
                                " AssetMas.IsRequireReturn, " +
                                " AssetMas.IsCriticalAsset, " +
                                " AssetMas.RecoveryTypeID, " +
                                " AssetMas.AffectsPayroll, " +
                                " AssetMas.PayrollImpact, " +
                                " AssetMas.PayrollHeaderID, " +
                                " AssetMas.CurrentAssetStatusID, " +
                                " RecoveryTypeMas.RecoveryTypeCode, " +
                                " RecoveryTypeMas.RecoveryTypeName, " +
                                " RecoveryTypeMas.RecoveryTypeDescription, " +
                                " CurrentAssetStatus.CurrentAssetStatusCode, " +
                                " CurrentAssetStatus.CurrentAssetStatusName, " +
                                " CurrentAssetStatus.CurrentAssetDescription, " +
                                " AssetCategoryMas.ClientID " +
                            " FROM " +
                                " AssetCategoryMas " +
                                " INNER JOIN ( " +
                                    " RecoveryTypeMas " +
                                    " INNER JOIN ( " +
                                        " CurrentAssetStatus " +
                                        " INNER JOIN AssetMas ON CurrentAssetStatus.CurrentAssetStatusID = AssetMas.PayrollHeaderID " +
                                    " ) ON RecoveryTypeMas.RecoveryTypeID = AssetMas.RecoveryTypeID " +
                                " ) ON AssetCategoryMas.AssetCatMasID = AssetMas.AssetCatMasID " +
                            " WHERE " +
                                " ( " +
                                    " ((AssetMas.IsActive) = True) " +
                                    " AND ((AssetMas.IsDeleted) = False) " +
                                    " AND ((AssetCategoryMas.ClientID) = " + txtClientID + ") " +
                                " ) " +
                            " ORDER BY " +
                                " AssetMas.AssetID;";

                strQuery = "SELECT " +
                                        " AssetMas.AssetID, " +
                                        " AssetMas.AssetCode, " +
                                        " AssetMas.AssetName, " +
                                        " AssetMas.AssetDescription, " +
                                        " AssetCategoryMas.AssetCatMasID, " +
                                        " AssetCategoryMas.AssetName AS AssetCategoryName, " +
                                        " AssetMas.OutstandingQuantity, " +
                                        " AssetCategoryMas.ParentAssetCatMasID, " +
                                        " CurrentAssetStatus.CurrentAssetStatusName, " +
                                        " AssetMas.IsActive, " +
                                        " AssetMas.IsDeleted, " +
                                        " AssetCategoryMas.ClientID " +
                                    " FROM " +
                                        " CurrentAssetStatus " +
                                        " INNER JOIN ( " +
                                            " AssetCategoryMas " +
                                            " INNER JOIN AssetMas ON AssetCategoryMas.AssetCatMasID = AssetMas.AssetCatMasID " +
                                        " ) ON CurrentAssetStatus.CurrentAssetStatusID = AssetMas.CurrentAssetStatusID " +
                                    " WHERE " +
                                        " ( " +
                                            " ((AssetMas.IsActive) = True) " +
                                            " AND ((AssetMas.IsDeleted) = False) " +
                                            " AND ((AssetCategoryMas.ClientID) = " + txtClientID + ") " +
                                        " ) " +
                                    " ORDER BY " +
                                        " AssetMas.AssetID Asc";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAssetInfoListingList = JsonConvert.DeserializeObject<List<AssetInfoListing>>(DataTableToJSon);
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return objAssetInfoListingList;
        }

        //public AssetInfoListing getAssetInfo(int txtAssetInfoID, int txtClientID)
        //{
        //    AssetInfoListing objAssetInfoListing = new AssetInfoListing();
        //    DataTable dt = new DataTable();

        //    try
        //    {
        //        conn = dbStaffSync.openDBConnection();

        //        string strQuery = "SELECT " + 
        //                                " AssetMas.AssetID, " + 
        //                                " AssetMas.AssetCode, " + 
        //                                " AssetMas.AssetName, " + 
        //                                " AssetMas.AssetDescription, " + 
        //                                " AssetMas.IsActive, " + 
        //                                " AssetMas.IsDeleted, " + 
        //                                " AssetMas.AssetCatMasID, " + 
        //                                " AssetMas.IsRecoverable, " + 
        //                                " AssetMas.IsRequireReturn, " + 
        //                                " AssetMas.IsCriticalAsset, " + 
        //                                " AssetMas.RecoveryTypeID, " + 
        //                                " AssetMas.AffectsPayroll, " + 
        //                                " AssetMas.PayrollImpact, " + 
        //                                " AssetMas.PayrollHeaderID, " + 
        //                                " AssetMas.CurrentAssetStatusID, " + 
        //                                " AssetCategoryMas.AssetCode, " + 
        //                                " AssetCategoryMas.AssetName, " + 
        //                                " AssetCategoryMas.AssetDescription, " + 
        //                                " RecoveryTypeMas.RecoveryTypeCode, " + 
        //                                " RecoveryTypeMas.RecoveryTypeName, " + 
        //                                " RecoveryTypeMas.RecoveryTypeDescription, " + 
        //                                " CurrentAssetStatus.CurrentAssetStatusCode, " + 
        //                                " CurrentAssetStatus.CurrentAssetStatusName, " + 
        //                                " CurrentAssetStatus.CurrentAssetDescription, " + 
        //                                " AssetCategoryMas.ClientID " + 
        //                            " FROM " + 
        //                                " RecoveryTypeMas INNER JOIN (CurrentAssetStatus INNER JOIN (AssetCategoryMas INNER JOIN AssetMas ON AssetCategoryMas.AssetCatMasID = AssetMas.AssetCatMasID) ON " + 
        //                                " CurrentAssetStatus.CurrentAssetStatusID = AssetMas.PayrollHeaderID) ON RecoveryTypeMas.RecoveryTypeID = AssetMas.RecoveryTypeID " + 
        //                            " WHERE " + 
        //                                " ( " + 
        //                                    " ((AssetMas.AssetID) = " + txtAssetInfoID + ") " +
        //                                    " AND((AssetMas.IsActive) = True) " +
        //                                    " AND((AssetMas.IsDeleted) = False) " +
        //                                    " AND((AssetCategoryMas.ClientID) = " + txtClientID + ") " +
        //                                " ) " +
        //                            " ORDER BY " +
        //                                " AssetMas.AssetID;";

        //        OleDbCommand cmd = conn.CreateCommand();
        //        cmd.CommandType = CommandType.Text;
        //        cmd.CommandText = strQuery;
        //        cmd.ExecuteNonQuery();

        //        OleDbDataAdapter da = new OleDbDataAdapter(cmd);
        //        da.Fill(dt);

        //        string DataTableToJSon = "";
        //        DataTableToJSon = JsonConvert.SerializeObject(dt);
        //        objAssetInfoListing = JsonConvert.DeserializeObject<AssetInfoListing>(DataTableToJSon);
        //    }
        //    catch (Exception ex)
        //    {
        //        //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
        //        conn = dbStaffSync.closeDBConnection();
        //    }
        //    finally
        //    {
        //        conn = dbStaffSync.closeDBConnection();
        //    }

        //    return objAssetInfoListing;
        //}

        public AssetInfoListing getAssetInfo(string txtAssetName, int txtClientID)
        {
            AssetInfoListing objAssetInfoListing = new AssetInfoListing();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " +
                                        " AssetMas.AssetID, " +
                                        " AssetMas.AssetCode, " +
                                        " AssetMas.AssetName, " +
                                        " AssetMas.AssetDescription, " +
                                        " AssetMas.IsActive, " +
                                        " AssetMas.IsDeleted, " +
                                        " AssetMas.AssetCatMasID, " +
                                        " AssetMas.IsRecoverable, " +
                                        " AssetMas.IsRequireReturn, " +
                                        " AssetMas.IsCriticalAsset, " +
                                        " AssetMas.RecoveryTypeID, " +
                                        " AssetMas.AffectsPayroll, " +
                                        " AssetMas.PayrollImpact, " +
                                        " AssetMas.PayrollHeaderID, " +
                                        " AssetMas.CurrentAssetStatusID, " +
                                        " AssetCategoryMas.AssetCode, " +
                                        " AssetCategoryMas.AssetName, " +
                                        " AssetCategoryMas.AssetDescription, " +
                                        " RecoveryTypeMas.RecoveryTypeCode, " +
                                        " RecoveryTypeMas.RecoveryTypeName, " +
                                        " RecoveryTypeMas.RecoveryTypeDescription, " +
                                        " CurrentAssetStatus.CurrentAssetStatusCode, " +
                                        " CurrentAssetStatus.CurrentAssetStatusName, " +
                                        " CurrentAssetStatus.CurrentAssetDescription, " +
                                        " AssetCategoryMas.ClientID " +
                                    " FROM " +
                                        " RecoveryTypeMas INNER JOIN (CurrentAssetStatus INNER JOIN (AssetCategoryMas INNER JOIN AssetMas ON AssetCategoryMas.AssetCatMasID = AssetMas.AssetCatMasID) ON " +
                                        " CurrentAssetStatus.CurrentAssetStatusID = AssetMas.PayrollHeaderID) ON RecoveryTypeMas.RecoveryTypeID = AssetMas.RecoveryTypeID " +
                                    " WHERE " +
                                        " ( " +
                                            " ((AssetMas.AssetName) = '" + txtAssetName + "') " + 
                                            " AND((AssetMas.IsActive) = True) " +
                                            " AND((AssetMas.IsDeleted) = False) " +
                                            " AND((AssetCategoryMas.ClientID) = " + txtClientID + ") " +
                                        " ) " +
                                    " ORDER BY " +
                                        " AssetMas.AssetID;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAssetInfoListing = JsonConvert.DeserializeObject<AssetInfoListing>(DataTableToJSon);
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return objAssetInfoListing;
        }

        public List<AssetInfoListing> getAssetsInfoFilter(string txtAssetName, int txtClientID)
        {
            List<AssetInfoListing> objAssetInfoListingList = new List<AssetInfoListing>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                //string strQuery = "SELECT " +
                //                        " AssetMas.AssetID, " +
                //                        " AssetMas.AssetCode, " +
                //                        " AssetMas.AssetName, " +
                //                        " AssetMas.AssetDescription, " +
                //                        " AssetMas.IsActive, " +
                //                        " AssetMas.IsDeleted, " +
                //                        " AssetMas.AssetCatMasID, " +
                //                        " AssetMas.IsRecoverable, " +
                //                        " AssetMas.IsRequireReturn, " +
                //                        " AssetMas.IsCriticalAsset, " +
                //                        " AssetMas.RecoveryTypeID, " +
                //                        " AssetMas.AffectsPayroll, " +
                //                        " AssetMas.PayrollImpact, " +
                //                        " AssetMas.PayrollHeaderID, " +
                //                        " AssetMas.CurrentAssetStatusID, " +
                //                        " AssetCategoryMas.AssetCode, " +
                //                        " AssetCategoryMas.AssetName, " +
                //                        " AssetCategoryMas.AssetDescription, " +
                //                        " RecoveryTypeMas.RecoveryTypeCode, " +
                //                        " RecoveryTypeMas.RecoveryTypeName, " +
                //                        " RecoveryTypeMas.RecoveryTypeDescription, " +
                //                        " CurrentAssetStatus.CurrentAssetStatusCode, " +
                //                        " CurrentAssetStatus.CurrentAssetStatusName, " +
                //                        " CurrentAssetStatus.CurrentAssetDescription, " +
                //                        " AssetCategoryMas.ClientID " +
                //                    " FROM " +
                //                        " RecoveryTypeMas INNER JOIN (CurrentAssetStatus INNER JOIN (AssetCategoryMas INNER JOIN AssetMas ON AssetCategoryMas.AssetCatMasID = AssetMas.AssetCatMasID) ON " +
                //                        " CurrentAssetStatus.CurrentAssetStatusID = AssetMas.PayrollHeaderID) ON RecoveryTypeMas.RecoveryTypeID = AssetMas.RecoveryTypeID " +
                //                    " WHERE " +
                //                        " ( " +
                //                            " ((AssetMas.AssetName) LIKE '*" + txtAssetName + "*') " +
                //                            " AND((AssetMas.IsActive) = True) " +
                //                            " AND((AssetMas.IsDeleted) = False) " +
                //                            " AND((AssetCategoryMas.ClientID) = " + txtClientID + ") " +
                //                        " ) " +
                //                    " ORDER BY " +
                //                        " AssetMas.AssetID;";

                string strQuery = "SELECT " + 
                                        " AssetMas.AssetID, " + 
                                        " AssetMas.AssetCode, " + 
                                        " AssetMas.AssetName, " + 
                                        " AssetMas.AssetDescription, " + 
                                        " AssetCategoryMas.AssetName AS AssetCategoryName, " + 
                                        " CurrentAssetStatus.CurrentAssetStatusName, " +
                                        " AssetCategoryMas.ParentAssetCatMasID, " +
                                        " AssetMas.IsActive, " + 
                                        " AssetMas.IsDeleted, " + 
                                        " AssetCategoryMas.ClientID " + 
                                    " FROM " + 
                                        " CurrentAssetStatus " + 
                                        " INNER JOIN ( " + 
                                            " AssetCategoryMas " + 
                                            " INNER JOIN AssetMas ON AssetCategoryMas.AssetCatMasID = AssetMas.AssetCatMasID " + 
                                        " ) ON CurrentAssetStatus.CurrentAssetStatusID = AssetMas.CurrentAssetStatusID " + 
                                    " WHERE " + 
                                        " ( " + 
                                            " ((AssetMas.AssetName) LIKE '%" + txtAssetName + "%') " + 
                                            " AND((AssetMas.IsActive) = True) " + 
                                            " AND((AssetMas.IsDeleted) = False) " + 
                                            " AND((AssetCategoryMas.ClientID) = " + txtClientID + ") " + 
                                        " ) " + 
                                    " ORDER BY " + 
                                        " AssetMas.AssetID Asc";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAssetInfoListingList = JsonConvert.DeserializeObject<List<AssetInfoListing>>(DataTableToJSon);
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return objAssetInfoListingList;
        }

        public List<AssetEditingList> getAssetsRequestList(int txtClientID)
        {
            List<AssetEditingList> objAssetEditingList = new List<AssetEditingList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " +
                                        " AssetMas.AssetID, " +
                                        " AssetMas.AssetCode, " +
                                        " AssetMas.AssetName, " +
                                        " EmpAssetRequest.AssetRequestID, " +
                                        " EmpAssetRequest.AssetRequestCode, " +
                                        " EmpAssetRequest.AssetRequestDate, " +
                                        " EmpAssetRequest.AssetRequestComments, " +
                                        " EmpAssetRequest.AssetRequestStatus, " +
                                        " EmpMas.EmpID, " +
                                        " EmpMas.EmpCode, " +
                                        " EmpMas.EmpName, " +
                                        " DesigMas.DesignationTitle, " +
                                        " DepMas.DepartmentTitle, " +
                                        " PersonalInfoMas.ContactNumber1, " +
                                        " PersonalInfoMas.ContactNumber2, " +
                                        " EmpMas.IsActive AS EmpMasIsActive, " +
                                        " EmpMas.IsDeleted AS EmpMasIsDeleted, " +
                                        " AssetCategoryMas.IsActive AS AssetCatIsActive, " +
                                        " AssetCategoryMas.IsDeleted AS AssetCatIsDeleted, " +
                                        " AssetMas.IsActive AS AssetMasIsActive, " +
                                        " AssetMas.IsDeleted AS AssetMasIsDeleted, " +
                                        " ClientMas.ClientID " +
                                    " FROM " +
                                        " ( " +
                                            " DesigMas " +
                                            " INNER JOIN ( " +
                                                " DepMas " +
                                                " INNER JOIN ( " +
                                                    " ( " +
                                                        " ClientMas " +
                                                        " INNER JOIN ( " +
                                                            " ( " +
                                                                " AssetCategoryMas " +
                                                                " INNER JOIN AssetMas ON AssetCategoryMas.AssetCatMasID = AssetMas.AssetCatMasID " +
                                                            " ) " +
                                                            " INNER JOIN EmpAssetRequest ON AssetMas.AssetID = EmpAssetRequest.AssetID " +
                                                        " ) ON ClientMas.ClientID = AssetCategoryMas.ClientID " +
                                                    " ) " +
                                                    " INNER JOIN EmpMas ON ClientMas.ClientID = EmpMas.ClientID " +
                                                " ) ON DepMas.DepartmentID = EmpMas.DepartmentID " +
                                            " ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID " +
                                        " ) " +
                                        " INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID " +
                                    " WHERE " +
                                        " (" +
                                            " ((EmpMas.IsActive) = True) " +
                                            " AND ((EmpAssetRequest.AssetRequestStatus) = False) " +
                                            " AND ((EmpMas.IsDeleted) = False) " +
                                            " AND ((AssetCategoryMas.IsActive) = True) " +
                                            " AND ((AssetCategoryMas.IsDeleted) = False) " +
                                            " AND ((AssetMas.IsActive) = True) " +
                                            " AND ((AssetMas.IsDeleted) = False) " +
                                            " AND ((PersonalInfoMas.GoldProfile) = False) " +
                                            " AND ((EmpMas.ResignedStatus) = False) " + 
                                            " AND ((ClientMas.ClientID) = " + txtClientID + ")" +
                                        " ) " +
                                    " ORDER BY " +
                                        " EmpMas.EmpID;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAssetEditingList = JsonConvert.DeserializeObject<List<AssetEditingList>>(DataTableToJSon);
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return objAssetEditingList;
        }

        public int GetAssetInfoByName(string AssetName)
        {
            int selectedAssetID = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT AssetID FROM AssetMas WHERE AssetName = '" + AssetName + "'";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;

                cmd.Parameters.AddWithValue("@AssetName", AssetName.Trim());
                object result = cmd.ExecuteScalar();
                if (result != null && result != DBNull.Value)
                {
                    selectedAssetID = Convert.ToInt32(result);
                }
                else
                {
                    selectedAssetID = 0;
                }
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return selectedAssetID;
        }

        public SelectedAssetInfo getSelectedAssetInfo(int AssetID)
        {
            List<SelectedAssetInfo> objSelectedAssetInfoList = new List<SelectedAssetInfo>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = @"SELECT
                                        AssetMas.AssetID,
                                        AssetMas.AssetCode,
                                        AssetMas.AssetName,
                                        AssetMas.TotalQuantity,
                                        AssetMas.OutstandingQuantity
                                    FROM
                                        AssetMas
                                    WHERE
                                        (((AssetMas.AssetID) = " + AssetID + "));";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objSelectedAssetInfoList = JsonConvert.DeserializeObject<List<SelectedAssetInfo>>(DataTableToJSon);
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return objSelectedAssetInfoList.FirstOrDefault();
        }

        public int InsertAssetInfo(string txtAssetCode, string txtAssetName, string txtAssetDescription, bool IsActive, bool IsDeleted, int AssetCatMasID, bool IsRecoverable, bool IsRequireReturn, bool IsCriticalAsset, int RecoveryTypeID, bool AffectsPayroll, string PayrollImpact, int PayrollHeaderID, int CurrentAssetStatusID, decimal TotalQuantity, decimal OutstandingQuantity)
        {
            int affectedRows = 0;
            try
            {
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("AssetMas", "AssetID");

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO AssetMas (AssetID, AssetCode, AssetName, AssetDescription, IsActive, IsDeleted, AssetCatMasID, IsRecoverable, IsRequireReturn, IsCriticalAsset, RecoveryTypeID, AffectsPayroll, PayrollImpact, PayrollHeaderID, CurrentAssetStatusID, TotalQuantity, OutstandingQuantity) VALUES " +
                 "(" + maxRowCount.Data + ",'" + "ACS-" + (maxRowCount.Data).ToString().PadLeft(4, '0').Trim() + "', '" + txtAssetName + "', '" + txtAssetDescription + "'," + IsActive + ", " + IsDeleted + ", " + AssetCatMasID + ", " + IsRecoverable + ", " + IsRequireReturn + ", " + IsCriticalAsset + ", " + RecoveryTypeID + ", " + AffectsPayroll + ", '" + PayrollImpact + "', " + PayrollHeaderID + ", " + CurrentAssetStatusID + "," + TotalQuantity + "," + OutstandingQuantity + ")";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = maxRowCount.Data;
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
            return affectedRows;
        }

        public int UpdateAssetInfo(int AssetID, string txtAssetCode, string txtAssetName, string txtAssetDescription, bool IsActive, bool IsDeleted, int txtAssetCatMasID, bool IsRecoverable, bool IsRequireReturn, bool IsCriticalAsset, int RecoveryTypeID, bool AffectsPayroll, string txtPayrollImpact, int PayrollHeaderID, int CurrentAssetStatusID)
        {
            try
            {
                conn = dbStaffSync.openDBConnection();
                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = "UPDATE AssetMas SET AssetCode=?, AssetName=?, AssetDescription=?, IsActive=?, IsDeleted=?, AssetCatMasID=?, IsRecoverable=?, IsRequireReturn=?, IsCriticalAsset=?, RecoveryTypeID=?, AffectsPayroll=?, PayrollImpact=?, PayrollHeaderID=?, CurrentAssetStatusID=? WHERE AssetID=?";
                    cmd.Parameters.Add("@AssetCode", OleDbType.VarWChar).Value = txtAssetCode ?? String.Empty;
                    cmd.Parameters.Add("@AssetName", OleDbType.VarWChar).Value = txtAssetName ?? String.Empty;
                    cmd.Parameters.Add("@AssetDescription", OleDbType.LongVarWChar).Value = txtAssetDescription ?? String.Empty;
                    cmd.Parameters.Add("@IsActive", OleDbType.Boolean).Value = IsActive;
                    cmd.Parameters.Add("@IsDeleted", OleDbType.Boolean).Value = IsDeleted;
                    cmd.Parameters.Add("@AssetCatMasID", OleDbType.Integer).Value = txtAssetCatMasID;
                    cmd.Parameters.Add("@IsRecoverable", OleDbType.Boolean).Value = IsRecoverable;
                    cmd.Parameters.Add("@IsRequireReturn", OleDbType.Boolean).Value = IsRequireReturn;
                    cmd.Parameters.Add("@IsCriticalAsset", OleDbType.Boolean).Value = IsCriticalAsset;
                    cmd.Parameters.Add("@RecoveryTypeID", OleDbType.Integer).Value = RecoveryTypeID;
                    cmd.Parameters.Add("@AffectsPayroll", OleDbType.Boolean).Value = AffectsPayroll;
                    cmd.Parameters.Add("@PayrollImpact", OleDbType.VarWChar).Value = txtPayrollImpact ?? String.Empty;
                    cmd.Parameters.Add("@PayrollHeaderID", OleDbType.Integer).Value = PayrollHeaderID;
                    cmd.Parameters.Add("@CurrentAssetStatusID", OleDbType.Integer).Value = CurrentAssetStatusID;
                    cmd.Parameters.Add("@AssetID", OleDbType.Integer).Value = AssetID;
                    return cmd.ExecuteNonQuery() > 0 ? AssetID : 0;
                }
            }
            finally { conn = dbStaffSync.closeDBConnection(); }
        }

        public int SoftDeleteAssetInfo(int assetID)
        {
            try
            {
                conn = dbStaffSync.openDBConnection();
                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = "UPDATE AssetMas SET IsActive=False, IsDeleted=True WHERE AssetID=? AND IsDeleted=False";
                    cmd.Parameters.Add("@AssetID", OleDbType.Integer).Value = assetID;
                    return cmd.ExecuteNonQuery() > 0 ? assetID : 0;
                }
            }
            finally { conn = dbStaffSync.closeDBConnection(); }
        }

        public int UpdateAssetRegisterBalanceInfo(int txtAssetID, decimal OutstandingQuantity)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE AssetMas SET " +
                                        " OutstandingQuantity = " + OutstandingQuantity +
                                  " WHERE " +
                                        " AssetID = " + txtAssetID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
            return affectedRows;
        }


        public int DeleteAssetInfo(int AssetID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE AssetMas SET IsDeleted = True " +
                                  " WHERE " +
                                        " AssetID = " + AssetID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = AssetID;
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
            return affectedRows;
        }

        public int InsertAssetMoreInfo(int AssetID, string txtSerialNumber, string txtModelNumber, string txtManufacturerInfo, string txtAssetTag, DateTime dtPurchaseDate, decimal txtPurchaseValue, string txtVendorName, string txtInvoiceNumber, string txtLocation, bool HasWarranty, DateTime dtWarrantyStartDate, DateTime dtWarrantyEndDate, DateTime dtLastServiceDate, DateTime dtNextServiceDate)
        {
            int affectedRows = 0;
            try
            {
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("AssetMasMoreDetails", "AssetMasMoreDetID");

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO AssetMasMoreDetails (AssetMasMoreDetID, AssetID, SerialNumber, ModelNumber, ManufacturerInfo, AssetTag, PurchaseDate, PurchaseValue, VendorName, InvoiceNumber, Location, WarrantyStartDate, WarrantyEndDate, HasWarranty, LastServiceDate, NextServiceDate) VALUES " +
                 "(" + maxRowCount.Data + ", " + AssetID + ", '" + txtSerialNumber + "', '" + txtModelNumber + "', '" + txtManufacturerInfo  + "', '" + txtAssetTag + "', '" + dtPurchaseDate.ToString("dd-MMM-yyyy") + "', " + txtPurchaseValue + ", '" + txtVendorName + "', '" + txtInvoiceNumber + "', '" + txtLocation +  "', '" + dtWarrantyStartDate.ToString("dd-MMM-yyyy") + "', '" + dtWarrantyEndDate.ToString("dd-MMM-yyyy") + "', " + HasWarranty + ", '" + dtLastServiceDate.ToString("dd-MMM-yyyy") + "', '" + dtWarrantyEndDate.ToString("dd-MMM-yyyy") + "')";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = maxRowCount.Data;
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
            return affectedRows;
        }

        public int UpdateAssetMoreInfo(int AssetMasMoreDetID, int AssetID, string txtSerialNumber, string txtModelNumber, string txtManufacturerInfo, string txtAssetTag, DateTime dtPurchaseDate, decimal txtPurchaseValue, string txtVendorName, string txtInvoiceNumber, string txtLocation, bool HasWarranty, DateTime dtWarrantyStartDate, DateTime dtWarrantyEndDate, DateTime dtLastServiceDate, DateTime dtNextServiceDate)
        {
            try
            {
                conn = dbStaffSync.openDBConnection();
                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = "UPDATE AssetMasMoreDetails SET SerialNumber=?, ModelNumber=?, ManufacturerInfo=?, PurchaseDate=?, VendorName=?, InvoiceNumber=?, WarrantyStartDate=?, WarrantyEndDate=?, HasWarranty=?, LastServiceDate=?, NextServiceDate=? WHERE AssetID=?";
                    cmd.Parameters.Add("@SerialNumber", OleDbType.VarWChar).Value = txtSerialNumber ?? String.Empty;
                    cmd.Parameters.Add("@ModelNumber", OleDbType.VarWChar).Value = txtModelNumber ?? String.Empty;
                    cmd.Parameters.Add("@ManufacturerInfo", OleDbType.LongVarWChar).Value = txtManufacturerInfo ?? String.Empty;
                    cmd.Parameters.Add("@PurchaseDate", OleDbType.Date).Value = dtPurchaseDate;
                    cmd.Parameters.Add("@VendorName", OleDbType.VarWChar).Value = txtVendorName ?? String.Empty;
                    cmd.Parameters.Add("@InvoiceNumber", OleDbType.VarWChar).Value = txtInvoiceNumber ?? String.Empty;
                    cmd.Parameters.Add("@WarrantyStartDate", OleDbType.Date).Value = dtWarrantyStartDate;
                    cmd.Parameters.Add("@WarrantyEndDate", OleDbType.Date).Value = dtWarrantyEndDate;
                    cmd.Parameters.Add("@HasWarranty", OleDbType.Boolean).Value = HasWarranty;
                    cmd.Parameters.Add("@LastServiceDate", OleDbType.Date).Value = dtLastServiceDate;
                    cmd.Parameters.Add("@NextServiceDate", OleDbType.Date).Value = dtNextServiceDate;
                    cmd.Parameters.Add("@AssetID", OleDbType.Integer).Value = AssetID;
                    return cmd.ExecuteNonQuery() > 0 ? AssetID : 0;
                }
            }
            finally { conn = dbStaffSync.closeDBConnection(); }
        }

        public int DeleteAssetMoreInfo(int AssetID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE AssetMasMoreDetails SET IsDeleted = True " +
                                  " WHERE " +
                                        " AssetID = " + AssetID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = AssetID;
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
            return affectedRows;
        }

        public int InsertAssetRequestInfo(string txtAssetRequestCode, bool IsActive, bool IsDeleted, int txtPersonalInfoID, int txtAssetRequestByID, DateTime dtAssetRequestDate, string txtAssetRequestComments, bool AssetRequestByStatus, DateTime dtRequestedDate, int txtRequestedTo, bool RequestedToStatus, string txtRequestedToComments, bool AssetRequestStatus)
        {
            int affectedRows = 0;
            try
            {
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("EmpAssetRequest", "AssetRequestID");

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO EmpAssetRequest (AssetRequestID, AssetRequestCode, IsActive, IsDeleted, PersonalInfoID, AssetRequestByID, AssetRequestDate, AssetRequestComments, AssetRequestByStatus, RequestedDate, RequestedTo, RequestedToStatus, RequestedToComments, AssetRequestStatus, OrderID) VALUES " + 
                 "(" + maxRowCount.Data + ",'" + "ASR-REQ-" + (maxRowCount.Data).ToString().PadLeft(4, '0').Trim() + "', " + IsActive + "," + IsDeleted + ", " + txtPersonalInfoID + ", " + txtAssetRequestByID + ", '" + dtAssetRequestDate.ToString("dd-MMM-yyyy") + "', '" + txtAssetRequestComments + "', " + AssetRequestByStatus + ", '" + dtRequestedDate.ToString("dd-MMM-yyyy") + "', " + txtRequestedTo + ", " + RequestedToStatus + ", '" + txtRequestedToComments + "', " + AssetRequestStatus + ", " + maxRowCount.Data + ")";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = maxRowCount.Data;
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
            return affectedRows;
        }


        public int InsertAssetRequestDetailInfo(int AssetRequestID, int AssetID, decimal AssetRequestQty, int AssetRequestByID, DateTime AssetRequestDate, string AssetRequestComments, bool AssetRequestByStatus, DateTime RequestedDate, int RequestedTo, bool RequestedToStatus, string RequestedToComments, bool AssetRequestStatus)
        {
            int affectedRows = 0;
            try
            {
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("EmpAssetRequestDetails", "AssetRequestDetailID");

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO EmpAssetRequestDetails (AssetRequestDetailID, AssetRequestID, AssetID, AssetRequestQty, AssetRequestByID, AssetRequestDate, AssetRequestComments, AssetRequestByStatus, RequestedDate, RequestedTo, RequestedToStatus, RequestedToComments, AssetRequestStatus) VALUES " +
                 "(" + maxRowCount.Data + "," + AssetRequestID + ", " + AssetID + ", " + AssetRequestQty + ", " + AssetRequestByID + ", '" + AssetRequestDate.ToString("dd-MMM-yyyy") + "', '" + AssetRequestComments + "', " + AssetRequestByStatus + ", '" + RequestedDate.ToString("dd-MMM-yyyy") + "', " + RequestedTo + ", " + RequestedToStatus + ", '" + RequestedToComments + "', " + AssetRequestStatus + ")";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = maxRowCount.Data;
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
            return affectedRows;
        }

        public int UpdateAssetRequestInfo(int AssetRequestID, int AssetID, bool IsActive, bool IsDeleted, int txtAssetRequestByID, DateTime dtAssetRequestDate, string txtAssetRequestComments, bool AssetRequestByStatus, DateTime dtRequestedDate, int txtRequestedTo, bool RequestedToStatus, string txtRequestedToComments, bool AssetRequestStatus)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE EmpAssetRequest SET " +
                                        "AssetID = " + AssetID + ", " +
                                        "IsActive = " + IsActive + ", " +
                                        "AssetRequestByID = " + txtAssetRequestByID + ", " +
                                        "AssetRequestDate = #" + dtAssetRequestDate.ToString("dd-MMM-yyyy") + "#, " +
                                        "AssetRequestComments = '" + txtAssetRequestComments + "', " +
                                        "AssetRequestByStatus = " + AssetRequestByStatus + ", " +
                                        "RequestedDate = #" + dtRequestedDate.ToString("dd-MMM-yyyy") + "#, " +
                                        "RequestedTo = " + txtRequestedTo + ", " +
                                        "RequestedToStatus = " + RequestedToStatus + ", " +
                                        "RequestedToComments = '" + txtRequestedToComments + "', " +
                                        "AssetRequestStatus = " + AssetRequestStatus +
                                " WHERE " +
                                    "AssetRequestID = " + AssetRequestID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = AssetRequestID;
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
            return affectedRows;
        }

        public int DeleteAssetRequestInfo(int AssetRequestID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE EmpAssetRequest SET IsDeleted = True " +
                                  "WHERE " +
                                  "AssetRequestID = " + AssetRequestID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = AssetRequestID;
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
            return affectedRows;
        }


        public int UpdateAssetRequestFirstApprover(int AssetRequestID, string FirstApproverStatus)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "";

                if(FirstApproverStatus == "Approved")
                {
                    strQuery = "UPDATE EmpAssetRequest SET AssetRequestByStatus = True, RequestedDate = #" + DateTime.Today.Date.ToString("dd-MMM-yyyy") + "#, RequestedToStatus = True, AssetRequestStatus = False WHERE AssetRequestID = " + AssetRequestID;
                }
                else if(FirstApproverStatus == "In Progress")
                {
                    strQuery = "UPDATE EmpAssetRequest SET AssetRequestByStatus = True, RequestedDate = #" + DateTime.Today.Date.ToString("dd-MMM-yyyy") + "#, RequestedToStatus = False, AssetRequestStatus = False WHERE AssetRequestID = " + AssetRequestID;
                }
                else if (FirstApproverStatus == "Cancelled" )
                {
                    strQuery = "UPDATE EmpAssetRequest SET IsActive = False, IsDeleted = True, AssetRequestByStatus = False, AssetRequestStatus = False WHERE AssetRequestID = " + AssetRequestID;
                }
                else if (FirstApproverStatus == "Rejected")
                {
                    strQuery = "UPDATE EmpAssetRequest SET IsActive = False, IsDeleted = True, AssetRequestByStatus = False, AssetRequestStatus = False WHERE AssetRequestID = " + AssetRequestID;
                }
                
                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = AssetRequestID;
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                conn = dbStaffSync.closeDBConnection();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
            return affectedRows;
        }


        public int UpdateAssetRequestSecondApprover(
            int AssetRequestID,
            string FirstApproverStatus)
        {
            if (AssetRequestID <= 0)
                throw new ArgumentException("Invalid Asset Request ID.");

            if (string.IsNullOrWhiteSpace(FirstApproverStatus))
                throw new ArgumentException("Approval status is required.");

            int affectedRows = 0;

            try
            {
                conn = dbStaffSync.openDBConnection();

                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;

                    switch (FirstApproverStatus)
                    {
                        case "Approved":
                            cmd.CommandText =
                                @"UPDATE EmpAssetRequest
                          SET AssetRequestStatus = True,
                              RequestedToStatus = True,
                              RequestedDate = ?
                          WHERE AssetRequestID = ?";

                            cmd.Parameters.Add(
                                "?", OleDbType.Date).Value = DateTime.Today;

                            cmd.Parameters.Add(
                                "?", OleDbType.Integer).Value = AssetRequestID;
                            break;

                        case "In Progress":
                            cmd.CommandText =
                                @"UPDATE EmpAssetRequest
                          SET AssetRequestStatus = False,
                              RequestedToStatus = False
                          WHERE AssetRequestID = ?";

                            cmd.Parameters.Add(
                                "?", OleDbType.Integer).Value = AssetRequestID;
                            break;

                        case "Cancelled":
                        case "Rejected":
                            cmd.CommandText =
                                @"UPDATE EmpAssetRequest
                          SET IsActive = False,
                              IsDeleted = True,
                              AssetRequestStatus = False
                          WHERE AssetRequestID = ?";

                            cmd.Parameters.Add(
                                "?", OleDbType.Integer).Value = AssetRequestID;
                            break;

                        default:
                            throw new ArgumentException(
                                "Unsupported approval status: " +
                                FirstApproverStatus);
                    }

                    affectedRows = cmd.ExecuteNonQuery();
                }

                if (affectedRows <= 0)
                {
                    throw new InvalidOperationException(
                        "No asset request record was updated. AssetRequestID: " +
                        AssetRequestID);
                }

                // Verify that the final approval status was actually saved.
                if (FirstApproverStatus == "Approved")
                {
                    using (OleDbCommand verifyCmd = conn.CreateCommand())
                    {
                        verifyCmd.CommandType = CommandType.Text;
                        verifyCmd.CommandText =
                            @"SELECT AssetRequestStatus
                      FROM EmpAssetRequest
                      WHERE AssetRequestID = ?";

                        verifyCmd.Parameters.Add(
                            "?", OleDbType.Integer).Value = AssetRequestID;

                        object result = verifyCmd.ExecuteScalar();

                        bool isApproved =
                            result != null &&
                            result != DBNull.Value &&
                            Convert.ToBoolean(result);

                        if (!isApproved)
                        {
                            throw new InvalidOperationException(
                                "Final approval verification failed for " +
                                "AssetRequestID: " + AssetRequestID);
                        }
                    }
                }

                return AssetRequestID;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "[ASSET SECOND APPROVAL UPDATE FAILED] " +
                    "AssetRequestID: " + AssetRequestID +
                    ", Status: " + FirstApproverStatus +
                    ", Error: " + ex);

                // Do not silently return zero. Let the API report the failure.
                throw;
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
        }


        // WebStaffSync: tenant-scoped asset master list including inactive assets.
        // Existing getAssetsInfoList() is intentionally unchanged for desktop callers.
        public List<AssetInfoListing> GetAssetsInfoListForWeb(int clientId)
        {
            var items = new List<AssetInfoListing>();
            DataTable dt = new DataTable();
            try
            {
                conn = dbStaffSync.openDBConnection();
                const string sql = @"SELECT
                    AssetMas.AssetID, AssetMas.AssetCode, AssetMas.AssetName,
                    AssetMas.AssetDescription, AssetMas.AssetCatMasID,
                    AssetCategoryMas.AssetName AS AssetCategoryName,
                    CStr(AssetMas.OutstandingQuantity) AS OutstandingQuantity,
                    AssetCategoryMas.ParentAssetCatMasID,
                    CurrentAssetStatus.CurrentAssetStatusName,
                    AssetMas.IsActive, AssetMas.IsDeleted
                FROM (AssetCategoryMas INNER JOIN AssetMas
                    ON AssetCategoryMas.AssetCatMasID = AssetMas.AssetCatMasID)
                    LEFT JOIN CurrentAssetStatus
                    ON CurrentAssetStatus.CurrentAssetStatusID = AssetMas.CurrentAssetStatusID
                WHERE AssetCategoryMas.ClientID = ? AND AssetMas.IsDeleted = False
                ORDER BY AssetMas.AssetID ASC";
                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = sql;
                    cmd.Parameters.Add("?", OleDbType.Integer).Value = clientId;
                    using (OleDbDataAdapter da = new OleDbDataAdapter(cmd)) da.Fill(dt);
                }
                string json = JsonConvert.SerializeObject(dt);
                items = JsonConvert.DeserializeObject<List<AssetInfoListing>>(json) ?? new List<AssetInfoListing>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("GetAssetsInfoListForWeb failed for ClientID {0}: {1}", clientId, ex);
                throw;
            }
            finally { conn = dbStaffSync.closeDBConnection(); }
            return items;
        }
    }
}

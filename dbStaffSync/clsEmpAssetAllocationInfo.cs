using ModelStaffSync;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.OleDb;
using System.Linq;
using System.Text;

namespace dbStaffSync
{
    public class clsEmpAssetAllocationInfo
    {
        dbStaffSync dbStaffSync = new dbStaffSync();
        OleDbConnection conn = null;
        DataSet dtDataset = null;
        clsGenFunc objGenFunc = new clsGenFunc();

        public clsEmpAssetAllocationInfo() { 

        }

        public void getEmployeeAssetRequestInfoList(int EmployeeID)
        {

        }

        public int UpdateAssetAllotmentStatus(int AssetRequestID, bool AssetAllotmentStatus)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE EmpAssetRequest SET " +
                                        "AssetAllotmentStatus = " + AssetAllotmentStatus +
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

        public int InsertEmployeeAssetAllocationShortInformation(
            int PersonalInfoID,
            int AssetID,
            DateTime TransDate,
            string Description,
            int AssetRequestID)
        {
            if (PersonalInfoID <= 0 || AssetID <= 0 || AssetRequestID <= 0)
                return 0;

            try
            {
                // Prevent duplicate employee allocation rows if the API retries the same approval.
                conn = dbStaffSync.openDBConnection();

                using (OleDbCommand existsCommand = conn.CreateCommand())
                {
                    existsCommand.CommandType = CommandType.Text;
                    existsCommand.CommandText =
                        @"SELECT TOP 1 EmpAssetAllocationID
                          FROM EmpAssetAllocation
                          WHERE PersonalInfoID = ?
                            AND AssetID = ?
                            AND AssetRequestID = ?";

                    existsCommand.Parameters.AddWithValue("@p1", PersonalInfoID);
                    existsCommand.Parameters.AddWithValue("@p2", AssetID);
                    existsCommand.Parameters.AddWithValue("@p3", AssetRequestID);

                    object existingId = existsCommand.ExecuteScalar();
                    if (existingId != null && existingId != DBNull.Value)
                        return Convert.ToInt32(existingId);
                }

                Response<int> maxRowCount =
                    objGenFunc.getMaxRowCount("EmpAssetAllocation", "EmpAssetAllocationID");

                if (maxRowCount == null || maxRowCount.Data <= 0)
                    return 0;

                using (OleDbCommand insertCommand = conn.CreateCommand())
                {
                    insertCommand.CommandType = CommandType.Text;
                    insertCommand.CommandText =
                        @"INSERT INTO EmpAssetAllocation
                          (EmpAssetAllocationID, PersonalInfoID, AssetID, TransDate,
                           CurrentAssetStatusID, Description, ParentEmpAssetAllocationID, AssetRequestID)
                          VALUES (?, ?, ?, ?, ?, ?, ?, ?)";

                    // OleDb uses positional parameter binding; keep this order aligned with VALUES.
                    insertCommand.Parameters.AddWithValue("@p1", maxRowCount.Data);
                    insertCommand.Parameters.AddWithValue("@p2", PersonalInfoID);
                    insertCommand.Parameters.AddWithValue("@p3", AssetID);
                    insertCommand.Parameters.AddWithValue("@p4", TransDate);
                    insertCommand.Parameters.AddWithValue("@p5", 2);
                    insertCommand.Parameters.AddWithValue("@p6", Description ?? String.Empty);
                    insertCommand.Parameters.AddWithValue("@p7", 0);
                    insertCommand.Parameters.AddWithValue("@p8", AssetRequestID);

                    int affectedRows = insertCommand.ExecuteNonQuery();
                    return affectedRows > 0 ? maxRowCount.Data : 0;
                }
            }
            catch
            {
                throw;
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
        }


        public int InsertEmployeeAssetAllocationInformation(int PersonalInfoID, int AssetID, DateTime TransDate, DateTime IssueDate, string IssueCondition, int IssuedBy, string IssueRemarks, DateTime ReturnDate, string ReturnCondition, int ReturnedTo, string ReturnRemarks, int CurrentAssetStatusID, string Description, int ParentEmpAssetAllocationID, int AssetRequestID)
        {
            int affectedRows = 0;
            try
            {

                Response<int> maxRowCount = objGenFunc.getMaxRowCount("EmpAssetAllocation", "EmpAssetAllocationID");

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO EmpAssetAllocation (EmpAssetAllocationID, PersonalInfoID, AssetID, TransDate, IssueDate, IssueCondition, IssuedBy, IssueRemarks, ReturnDate, ReturnCondition, ReturnedTo, ReturnRemarks, CurrentAssetStatusID, Description, ParentEmpAssetAllocationID, AssetRequestID) VALUES " +
                 "(" + maxRowCount.Data + "," + PersonalInfoID + "," + AssetID + ",'" + TransDate + "','" + IssueDate + "','" + IssueCondition + "'," + IssuedBy + ",'" + IssueRemarks + "','" + ReturnDate + "','" + ReturnCondition + "'," + ReturnedTo + ",'" + ReturnRemarks + "'," + CurrentAssetStatusID + ",'" + Description + "'," + ParentEmpAssetAllocationID + "," + AssetRequestID + ")";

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

        public int UdpateNomineeInfo(int txtNomineeID, string txtNomineePerson, int EmpID, int txtNomineeRelationship, string txtContactNumber)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE NomineeMas SET " +
                "NomineePerson = '" + txtNomineePerson + "', RelationShipID = " + txtNomineeRelationship + ", ContactNumber = '" + txtContactNumber + "'" +
                " WHERE NomineeID = " + txtNomineeID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = txtNomineeID;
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
    }
}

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
    public class clsAssetRegister
    {
        dbStaffSync dbStaffSync = new dbStaffSync();
        OleDbConnection conn = null;
        DataSet dtDataset;
        clsGenFunc objGenFunc = new clsGenFunc();

        // -----------------------------------------------------------------------------
        // My Assets dashboard - ADD THIS METHOD INSIDE the existing clsAssetRegister
        // class, before its final closing brace. Do not replace existing DAL methods.
        // -----------------------------------------------------------------------------
        public DataTable GetEmployeeAssetDashboardInformation(int employeeId, int clientId)
        {
            if (employeeId <= 0)
                throw new ArgumentException("A valid employee ID is required.", "employeeId");
            if (clientId <= 0)
                throw new ArgumentException("A valid client ID is required.", "clientId");

            DataTable result = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string sql = @"SELECT
                                        E.EmpID,
                                        R.AssetRequestID,
                                        EA.EmpAssetAllocationID,
                                        EA.AssetID,
                                        A.AssetCode,
                                        A.AssetName,
                                        A.AssetDescription,
                                        C.AssetCatMasID,
                                        C.AssetCode AS CategoryCode,
                                        C.AssetName AS AssetCategoryName,
                                        AMD.SerialNumber,
                                        AMD.ModelNumber,
                                        AMD.AssetTag,
                                        RD.AssetRequestQty AS RequestedQuantity,
                                        R.AssetRequestDate AS RequestDate,
                                        R.RequestedDate AS ApprovedDate,
                                        EA.IssueDate AS AllottedDate,
                                        EA.IssueCondition,
                                        EA.IssuedBy,
                                        EA.IssueRemarks,
                                        EA.ReturnDate,
                                        EA.ReturnCondition,
                                        EA.ReturnedTo,
                                        EA.ReturnRemarks
                                    FROM
                                        (
                                            (
                                                (
                                                    (
                                                        (
                                                            EmpAssetRequest AS R
                                                            INNER JOIN EmpMas AS E ON R.AssetRequestByID = E.EmpID
                                                        )
                                                        INNER JOIN EmpAssetAllocation AS EA ON R.AssetRequestID = EA.AssetRequestID
                                                    )
                                                    INNER JOIN EmpAssetRequestDetails AS RD ON (R.AssetRequestID = RD.AssetRequestID)
                                                    AND (EA.AssetID = RD.AssetID)
                                                )
                                                INNER JOIN AssetMas AS A ON EA.AssetID = A.AssetID
                                            )
                                            INNER JOIN AssetCategoryMas AS C ON A.AssetCatMasID = C.AssetCatMasID
                                        )
                                        LEFT JOIN AssetMasMoreDetails AS AMD ON A.AssetID = AMD.AssetID
                                    WHERE
                                        E.EmpID = ?
                                        AND E.ClientID = ?
                                    ORDER BY
                                        EA.IssueDate DESC,
                                        EA.EmpAssetAllocationID DESC;";

                using (OleDbCommand command = conn.CreateCommand())
                {
                    command.CommandType = CommandType.Text;
                    command.CommandText = sql;

                    // OleDb parameters are positional. Keep this order aligned with the ? marks.
                    command.Parameters.Add("?", OleDbType.Integer).Value = employeeId;
                    command.Parameters.Add("?", OleDbType.Integer).Value = clientId;

                    using (OleDbDataAdapter adapter = new OleDbDataAdapter(command))
                    {
                        adapter.Fill(result);
                    }
                }

                return result;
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


        /// <summary>
        /// Returns one row per asset request raised by the employee that has not
        /// completed the approval workflow. Multiple requested asset detail rows
        /// are grouped under their parent AssetRequestID.
        /// </summary>
        public DataTable GetEmployeePendingAssetRequests(int employeeId, int clientId)
        {
            if (employeeId <= 0)
                throw new ArgumentException("A valid employee ID is required.", "employeeId");
            if (clientId <= 0)
                throw new ArgumentException("A valid client ID is required.", "clientId");

            DataTable result = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string sql = @"
                    SELECT
                        R.AssetRequestID,
                        R.AssetRequestCode AS RequestReference,
                        R.AssetRequestDate AS RequestDate,
                        First(R.AssetRequestComments) AS RequestComments,
                        Count(RD.AssetRequestDetailID) AS RequestedAssets,
                        Sum(RD.AssetRequestQty) AS RequestedQuantity,
                        IIf(R.AssetRequestByStatus = False,
                            'Pending with First Approver',
                            IIf(R.RequestedToStatus = True AND R.AssetRequestStatus = False,
                                'Pending with Second Approver',
                                'Awaiting Approval')) AS CurrentApprovalStage
                    FROM
                        EmpAssetRequest AS R
                        INNER JOIN EmpAssetRequestDetails AS RD
                            ON R.AssetRequestID = RD.AssetRequestID
                    WHERE
                        R.AssetRequestByID = ?
                        AND R.AssetRequestStatus = False
                        AND R.IsActive = True
                        AND R.IsDeleted = False
                    GROUP BY
                        R.AssetRequestID,
                        R.AssetRequestCode,
                        R.AssetRequestDate,
                        R.AssetRequestByStatus,
                        R.RequestedToStatus,
                        R.AssetRequestStatus
                    ORDER BY
                        R.AssetRequestDate DESC,
                        R.AssetRequestID DESC;";

                using (OleDbCommand command = conn.CreateCommand())
                {
                    command.CommandType = CommandType.Text;
                    command.CommandText = sql;
                    command.Parameters.Add("?", OleDbType.Integer).Value = employeeId;

                    using (OleDbDataAdapter adapter = new OleDbDataAdapter(command))
                    {
                        adapter.Fill(result);
                    }
                }

                return result;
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

        //public AssetInfo getAssetRegisterInfo(int txtAssetID)
        //{
        //    List<AssetInfo> objAssetInfoList = new List<AssetInfo>();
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
        //                                " AssetMas.CurrentAssetStatusID " + 
        //                            " FROM " + 
        //                                " AssetMas " + 
        //                            " WHERE " + 
        //                                " AssetMas.AssetID = " + txtAssetInfoID;

        //        OleDbCommand cmd = conn.CreateCommand();
        //        cmd.CommandType = CommandType.Text;
        //        cmd.CommandText = strQuery;
        //        cmd.ExecuteNonQuery();

        //        OleDbDataAdapter da = new OleDbDataAdapter(cmd);
        //        da.Fill(dt);

        //        string DataTableToJSon = "";
        //        DataTableToJSon = JsonConvert.SerializeObject(dt);
        //        objAssetInfoList = JsonConvert.DeserializeObject<List<AssetInfo>>(DataTableToJSon);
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

        //    if (objAssetInfoList.Count > 0)
        //        return objAssetInfoList[0];
        //    else
        //        return new AssetInfo();
        //}

        public List<CurrentAssetStatusModel> GetCurrentAssetStatus()
        {
            List<CurrentAssetStatusModel> objCurrentAssetStatusList = new List<CurrentAssetStatusModel>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT * FROM CurrentAssetStatus WHERE IsDeleted = false";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objCurrentAssetStatusList = JsonConvert.DeserializeObject<List<CurrentAssetStatusModel>>(DataTableToJSon);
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

            return objCurrentAssetStatusList;
        }

        public SpecificAssetRegisterInfo getSpecificAssetRegisterInfo(int AssetID, int EmpAssetRequestID)
        {
            List<SpecificAssetRegisterInfo> objSpecificAssetRegisterInfoList = new List<SpecificAssetRegisterInfo>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = @"SELECT
                                        AssetRegister.AssetRegID,
                                        AssetRegister.AssetID,
                                        AssetRegister.CBalance,
                                        AssetRegister.EmpAdvanceRequestID
                                    FROM
                                        AssetRegister
                                    WHERE
                                        (
                                            ((AssetRegister.AssetID) = " + AssetID + @")
                                            AND ((AssetRegister.EmpAdvanceRequestID) = " + EmpAssetRequestID + @")
                                        );";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objSpecificAssetRegisterInfoList = JsonConvert.DeserializeObject<List<SpecificAssetRegisterInfo>>(DataTableToJSon);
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

            if (objSpecificAssetRegisterInfoList.Count > 0)
                return objSpecificAssetRegisterInfoList[0];
            else
                return new SpecificAssetRegisterInfo();
        }

        public List<AssetsAssociatedWithRequest> getEmployeeAssetRequestInfoDetails(int EmpAssetRequestID)
        {
            List<AssetsAssociatedWithRequest> objAssetsAssociatedWithRequestList = new List<AssetsAssociatedWithRequest>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = @"SELECT
                                            EmpAssetRequestDetails.AssetRequestDetailID,
                                            EmpAssetRequestDetails.AssetID,
                                            EmpAssetRequestDetails.AssetRequestQty,
                                            EmpAssetRequestDetails.AssetRequestID
                                        FROM
                                            EmpAssetRequestDetails
                                        WHERE
                                            (((EmpAssetRequestDetails.AssetRequestID) = " + EmpAssetRequestID + @"))
                                        ORDER BY
                                            EmpAssetRequestDetails.AssetRequestDetailID Asc;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAssetsAssociatedWithRequestList = JsonConvert.DeserializeObject<List<AssetsAssociatedWithRequest>>(DataTableToJSon);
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

            return objAssetsAssociatedWithRequestList;
        }

        public AssetRegister getSpecificAssetRegisterInfo(int AssetID, DateTime AssetTRDate, int EmpAssetRequestID)
        {
            List<AssetRegister> objAssetRegisterInfo = new List<AssetRegister>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " +
                                        " AssetRegister.AssetRegID, " +
                                        " AssetRegister.AssetID, " +
                                        " AssetRegister.AssetTRDate, " +
                                        " AssetRegister.OBalance, " +
                                        " AssetRegister.CrBalance, " +
                                        " AssetRegister.DrBalance, " +
                                        " AssetRegister.CBalance, " +
                                        " AssetRegister.TRType, " +
                                        " AssetRegister.Comments, " +
                                        " AssetRegister.OrderID, " +
                                        " AssetRegister.EmpAdvanceRequestID " +
                                    " FROM " +
                                        " AssetRegister " +
                                    " WHERE " +
                                            " AssetRegister.AssetID = " + AssetID +
                                            " AND AssetRegister.AssetTRDate = #" + AssetTRDate.ToString("dd-MMM-yyyy") + "# " +
                                            " AND AssetRegister.TRType = 'Rq' " +
                                            " AND AssetRegister.EmpAdvanceRequestID = " + EmpAssetRequestID +
                                        ";";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAssetRegisterInfo = JsonConvert.DeserializeObject<List<AssetRegister>>(DataTableToJSon);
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

            if (objAssetRegisterInfo.Count > 0)
                return objAssetRegisterInfo[0];
            else
                return new AssetRegister();
        }

        public int InsertAssetRegisterInfo(int txtAssetID, DateTime dtAssetTRDate, decimal txtOBalance, decimal txtCrBalance, decimal txtDrBalance, decimal txtCBalance, string txtTRType, string txtComments, int txtEmpAdvanceRequestID)
        {
            int affectedRows = 0;
            try
            {
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("AssetRegister", "AssetRegID");

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO AssetRegister (AssetRegID, AssetID, AssetTRDate, OBalance, CrBalance, DrBalance, CBalance, TRType, Comments, OrderID, EmpAdvanceRequestID) VALUES " +
                 "(" + maxRowCount.Data + "," + txtAssetID + ", '" + dtAssetTRDate.ToString("dd-MMM-yyyy") + "', " + txtOBalance + "," + txtCrBalance + ", " + txtDrBalance + ", " + txtCBalance + ", '" + txtTRType + "', '" + txtComments + "', " + maxRowCount.Data + ", " + txtEmpAdvanceRequestID + ")";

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

        public int UpdateAssetRegisterInfo(int txtAssetRegID, int txtAssetID, DateTime dtAssetTRDate, decimal txtOBalance, decimal txtCrBalance, decimal txtDrBalance, decimal txtCBalance, string txtTRType, string txtComments, int txtEmpAdvanceRequestID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE AssetRegister SET " +
                                        " AssetID = " + txtAssetID + ", AssetTRDate = '" + dtAssetTRDate.ToString("dd-MMM-yyyy") + "', OBalance = " + txtOBalance + ", CrBalance = " + txtCrBalance + ", DrBalance = " + txtDrBalance + ", CBalance = " + txtCBalance + ", TRType = '" + txtTRType + "', Comments = '" + txtComments + "'" +
                                  " WHERE " +
                                        " AssetRegID = " + txtAssetRegID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = txtAssetRegID;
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

        public int DeleteAssetRegisterInfo(int txtAssetRegID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "DELETE * FROM AssetRegister " +
                                  " WHERE " +
                                        " AssetID = " + txtAssetRegID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = txtAssetRegID;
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

        public int UpdatgeEmployeeAssetAllocationInfo(int EmpAssetAllocationID, int AssetID, DateTime IssueDate, string IssueCondition, int IssuedBy, string IssueRemarks, int CurrentAssetStatusID, int AssetRequestID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = @"UPDATE EmpAssetAllocation SET 
                                            IssueDate = #" + IssueDate.ToString("dd-MMM-yyyy") + @"#, 
                                            IssueCondition = '" + IssueCondition + @"', 
                                            IssuedBy = " + IssuedBy + @",
                                            IssueRemarks = '" + IssueRemarks + @"',
                                            CurrentAssetStatusID = " + CurrentAssetStatusID + @"
                                    WHERE 
                                        EmpAssetAllocationID = " + EmpAssetAllocationID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = EmpAssetAllocationID;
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

        public List<AssetApproverPendingList> EmployeeSpecificApprovalPendingAssetList(int txtEmpID)
        {
            List<AssetApproverPendingList> objAssetApproverPendingListInfo = new List<AssetApproverPendingList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = @"SELECT
                                        R.AssetRequestID,
                                        R.AssetRequestCode,
                                        R.AssetRequestDate,
                                        R.RequestedDate AS FirstApprovalDate,
                                        E.EmpID AS EmpID,
                                        E.EmpCode AS EmpCode,
                                        E.EmpName AS EmpName,
                                        D.DesignationTitle,
                                        P.DepartmentTitle,
                                        C.AssetCatMasID,
                                        C.AssetName AS AssetCategoryName,
                                        A.AssetID,
                                        A.AssetCode,
                                        A.AssetName,
                                        RD.AssetRequestDetailID,
                                        RD.AssetRequestQty AS AssetRequestQty,
                                        R.AssetRequestByID,
                                        R.AssetRequestComments AS AssetRequestComments,
                                        AP.EmpID AS ApproverID,
                                        AP.EmpCode AS ApproverCode,
                                        AP.EmpName AS ApproverName,
                                        R.RequestedDate,
                                        R.AssetRequestByStatus,
                                        IIf(
                                            R.AssetRequestByStatus = False,
                                            ""Pending with First Approver"",
                                            ""Pending with Second Approver""
                                        ) AS RequestStatus,
                                        CL.ClientID
                                    FROM
                                        (
                                            (
                                                DesigMas AS D
                                                INNER JOIN (
                                                    DepMas AS P
                                                    INNER JOIN (
                                                        ClientMas AS CL
                                                        INNER JOIN (
                                                            (
                                                                (
                                                                    EmpAssetRequest AS R
                                                                    INNER JOIN EmpAssetRequestDetails AS RD ON R.AssetRequestID = RD.AssetRequestID
                                                                )
                                                                INNER JOIN EmpMas AS E ON R.AssetRequestByID = E.EmpID
                                                            )
                                                            INNER JOIN EmpMas AS AP ON R.RequestedTo = AP.EmpID
                                                        ) ON CL.ClientID = E.ClientID
                                                    ) ON P.DepartmentID = E.DepartmentID
                                                ) ON D.DesignationID = E.EmpDesignationID
                                            )
                                            INNER JOIN (
                                                AssetCategoryMas AS C
                                                INNER JOIN AssetMas AS A ON C.AssetCatMasID = A.AssetCatMasID
                                            ) ON A.AssetID = RD.AssetID
                                        )
                                    WHERE
                                        E.EmpID = " + txtEmpID + @"
                                        AND R.AssetRequestStatus = False
                                        AND R.IsActive = True
                                        AND R.IsDeleted = False
                                        AND C.ClientID = CL.ClientID
                                        AND (
                                            (R.AssetRequestByStatus = False AND R.RequestedToStatus = False)
                                            OR
                                            (R.AssetRequestByStatus = True AND R.RequestedToStatus = True)
                                        )
                                    ORDER BY
                                        R.AssetRequestID,
                                        R.AssetRequestDate;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAssetApproverPendingListInfo = JsonConvert.DeserializeObject<List<AssetApproverPendingList>>(DataTableToJSon);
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

            return objAssetApproverPendingListInfo;
        }

        public List<AssetApproverPendingList> ApprovalPendingAssetApprovalList(int txtClientID)
        {
            List<AssetApproverPendingList> objAssetApproverPendingListInfo = new List<AssetApproverPendingList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = @"SELECT
                                        E.EmpID,
                                        E.EmpCode,
                                        E.EmpName,
                                        D.DesignationTitle,
                                        P.DepartmentTitle,
                                        C.AssetCatMasID,
                                        C.AssetName AS AssetCategoryName,
                                        A.AssetID,
                                        A.AssetCode,
                                        A.AssetName,
                                        R.AssetRequestID,
                                        R.AssetRequestCode,
                                        R.AssetRequestDate,
                                        R.AssetRequestByID,
                                        R.AssetRequestComments,
                                        R.AssetRequestByStatus,
                                        IIf(R.AssetRequestByStatus = False, ""Pending"", """") AS RequestStatus,
                                        R.RequestedTo,
                                        R.RequestedDate,
                                        R.RequestedToStatus,
                                        R.RequestedToComments,
                                        R.AssetRequestStatus,
                                        CL.ClientID
                                    FROM
                                        DesigMas AS D
                                        INNER JOIN (
                                            DepMas AS P
                                            INNER JOIN (
                                                ClientMas AS CL
                                                INNER JOIN (
                                                    (
                                                        AssetCategoryMas AS C
                                                        INNER JOIN AssetMas AS A ON C.AssetCatMasID = A.AssetCatMasID
                                                    )
                                                    INNER JOIN (
                                                        (
                                                            EmpAssetRequest AS R
                                                            INNER JOIN EmpAssetRequestDetails AS RD ON R.AssetRequestID = RD.AssetRequestID
                                                        )
                                                        INNER JOIN EmpMas AS E ON R.AssetRequestByID = E.EmpID
                                                    ) ON A.AssetID = RD.AssetID
                                                ) ON CL.ClientID = E.ClientID
                                            ) ON P.DepartmentID = E.DepartmentID
                                        ) ON D.DesignationID = E.EmpDesignationID
                                    WHERE
                                        E.EmpID > 1
                                        AND R.AssetRequestByStatus = False
                                        AND R.RequestedToStatus = False
                                        AND R.AssetRequestStatus = False
                                        AND CL.ClientID = " + txtClientID + @"
                                        AND R.IsActive = True
                                        AND R.IsDeleted = False
                                        AND C.ClientID = CL.ClientID
                                    ORDER BY
                                        R.AssetRequestID,
                                        R.AssetRequestDate;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAssetApproverPendingListInfo = JsonConvert.DeserializeObject<List<AssetApproverPendingList>>(DataTableToJSon);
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

            return objAssetApproverPendingListInfo;
        }

        public List<AssetApproverPendingList> FirstApprovalPendingAssetApprovalList(int txtClientID, int FirstApproverID)
        {
            List<AssetApproverPendingList> objAssetApproverPendingListInfo = new List<AssetApproverPendingList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                // First-level approval queue:
                // AssetRequestByID is the requester; RequestedTo is the assigned approver.
                // AssetID is stored in EmpAssetRequestDetails, not EmpAssetRequest.
                string strQuery = @"
                    SELECT
                        E.EmpID,
                        E.EmpCode,
                        E.EmpName,
                        D.DesignationTitle,
                        P.DepartmentTitle,
                        C.AssetCatMasID,
                        C.AssetName AS AssetCategoryName,
                        RD.AssetRequestDetailID,
                        A.AssetID,
                        A.AssetCode,
                        A.AssetName,
                        R.AssetRequestID,
                        R.AssetRequestCode,
                        R.AssetRequestDate,
                        R.AssetRequestByID,
                        R.AssetRequestComments,
                        R.AssetRequestByStatus,
                        IIf(R.AssetRequestByStatus = False, ""Pending"", """") AS RequestStatus,
                        R.RequestedTo,
                        R.RequestedDate,
                        R.RequestedToStatus,
                        R.RequestedToComments,
                        R.AssetRequestStatus,
                        CL.ClientID
                    FROM
                        DesigMas AS D
                        INNER JOIN
                        (
                            DepMas AS P
                            INNER JOIN
                            (
                                ClientMas AS CL
                                INNER JOIN
                                (
                                    (
                                        AssetCategoryMas AS C
                                        INNER JOIN AssetMas AS A
                                            ON C.AssetCatMasID = A.AssetCatMasID
                                    )
                                    INNER JOIN
                                    (
                                        (
                                            EmpAssetRequest AS R
                                            INNER JOIN EmpAssetRequestDetails AS RD
                                                ON R.AssetRequestID = RD.AssetRequestID
                                        )
                                        INNER JOIN EmpMas AS E
                                            ON R.AssetRequestByID = E.EmpID
                                    )
                                        ON A.AssetID = RD.AssetID
                                )
                                    ON CL.ClientID = E.ClientID
                            )
                                ON P.DepartmentID = E.DepartmentID
                        )
                            ON D.DesignationID = E.EmpDesignationID
                    WHERE
                        E.EmpID > 1
                        AND R.RequestedTo = " + FirstApproverID + @"
                        AND R.AssetRequestByStatus = False
                        AND R.RequestedToStatus = False
                        AND R.AssetRequestStatus = False
                        AND R.IsActive = True
                        AND R.IsDeleted = False
                        AND CL.ClientID = " + txtClientID + @"
                        AND C.ClientID = CL.ClientID
                    ORDER BY
                        R.AssetRequestID,
                        R.AssetRequestDate;";

                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = strQuery;

                    using (OleDbDataAdapter da = new OleDbDataAdapter(cmd))
                    {
                        da.Fill(dt);
                    }
                }

                string dataTableToJson = JsonConvert.SerializeObject(dt);
                objAssetApproverPendingListInfo =
                    JsonConvert.DeserializeObject<List<AssetApproverPendingList>>(dataTableToJson)
                    ?? new List<AssetApproverPendingList>();
            }
            catch (Exception)
            {
                objAssetApproverPendingListInfo = new List<AssetApproverPendingList>();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return objAssetApproverPendingListInfo;
        }

        public List<AssetApproverPendingList> SecondApprovalPendingAssetApprovalList(int txtClientID, int SecondApproverID)
        {
            List<AssetApproverPendingList> objAssetApproverPendingListInfo = new List<AssetApproverPendingList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                // Second-level approval queue:
                // AssetID is stored in EmpAssetRequestDetails, not EmpAssetRequest.
                string strQuery = @"
                    SELECT
                        E.EmpID,
                        E.EmpCode,
                        E.EmpName,
                        D.DesignationTitle,
                        P.DepartmentTitle,
                        C.AssetCatMasID,
                        C.AssetName AS AssetCategoryName,
                        RD.AssetRequestDetailID,
                        A.AssetID,
                        A.AssetCode,
                        A.AssetName,
                        R.AssetRequestID,
                        R.AssetRequestCode,
                        R.AssetRequestDate,
                        R.AssetRequestByID,
                        R.AssetRequestComments,
                        R.AssetRequestByStatus,
                        IIf(R.AssetRequestStatus = False, ""Pending"", """") AS RequestStatus,
                        R.RequestedTo,
                        R.RequestedDate,
                        R.RequestedToStatus,
                        R.RequestedToComments,
                        R.AssetRequestStatus,
                        CL.ClientID
                    FROM
                        DesigMas AS D
                        INNER JOIN
                        (
                            DepMas AS P
                            INNER JOIN
                            (
                                ClientMas AS CL
                                INNER JOIN
                                (
                                    (
                                        AssetCategoryMas AS C
                                        INNER JOIN AssetMas AS A
                                            ON C.AssetCatMasID = A.AssetCatMasID
                                    )
                                    INNER JOIN
                                    (
                                        (
                                            EmpAssetRequest AS R
                                            INNER JOIN EmpAssetRequestDetails AS RD
                                                ON R.AssetRequestID = RD.AssetRequestID
                                        )
                                        INNER JOIN EmpMas AS E
                                            ON R.AssetRequestByID = E.EmpID
                                    )
                                        ON A.AssetID = RD.AssetID
                                )
                                    ON CL.ClientID = E.ClientID
                            )
                                ON P.DepartmentID = E.DepartmentID
                        )
                            ON D.DesignationID = E.EmpDesignationID
                    WHERE
                        E.EmpID > 1
                        AND R.RequestedTo = " + SecondApproverID + @"
                        AND R.AssetRequestByStatus = True
                        AND R.RequestedToStatus = True
                        AND R.AssetRequestStatus = False
                        AND R.IsActive = True
                        AND R.IsDeleted = False
                        AND CL.ClientID = " + txtClientID + @"
                        AND C.ClientID = CL.ClientID
                    ORDER BY
                        R.AssetRequestID,
                        R.AssetRequestDate;";

                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = strQuery;

                    using (OleDbDataAdapter da = new OleDbDataAdapter(cmd))
                    {
                        da.Fill(dt);
                    }
                }

                string dataTableToJson = JsonConvert.SerializeObject(dt);
                objAssetApproverPendingListInfo =
                    JsonConvert.DeserializeObject<List<AssetApproverPendingList>>(dataTableToJson)
                    ?? new List<AssetApproverPendingList>();
            }
            catch (Exception)
            {
                objAssetApproverPendingListInfo = new List<AssetApproverPendingList>();
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return objAssetApproverPendingListInfo;
        }

        public List<ApprovedAssetInformationRequestList> getApprovedAssetInformationRequestList(int ClientID)
        {
            List<ApprovedAssetInformationRequestList> objApprovedAssetInformationRequestListInfo = new List<ApprovedAssetInformationRequestList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = @"";
                strQuery = @"SELECT
                                EmpMas.EmpID,
                                EmpMas.EmpCode,
                                EmpMas.EmpName,
                                DepMas.DepartmentTitle,
                                DesigMas.DesignationTitle,
                                PersonalInfoMas.PersonalInfoID,
                                EmpAssetRequest.AssetRequestID,
                                EmpAssetRequest.AssetRequestCode,
                                EmpAssetRequest.AssetRequestDate,
                                EmpAssetRequest.AssetRequestComments,
                                EmpAssetRequest.RequestedDate,
                                EmpAssetRequest.RequestedTo,
                                EmpAssetRequest.RequestedToComments,
                                EmpAssetRequest.AssetRequestStatus,
                                EmpAssetRequest.AssetRequestByID,
                                EmpAssetRequest.AssetRequestByStatus,
                                EmpAssetRequest.RequestedToStatus,
                                ClientMas.ClientID
                            FROM
                                (
                                    (
                                        DesigMas
                                        INNER JOIN (
                                            DepMas
                                            INNER JOIN (
                                                ClientMas
                                                INNER JOIN EmpMas ON ClientMas.ClientID = EmpMas.ClientID
                                            ) ON DepMas.DepartmentID = EmpMas.DepartmentID
                                        ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID
                                    )
                                    INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID
                                )
                                INNER JOIN EmpAssetRequest ON PersonalInfoMas.PersonalInfoID = EmpAssetRequest.PersonalInfoID
                            WHERE
                                (
                                    ((EmpAssetRequest.AssetRequestStatus) = True)
                                    AND ((EmpAssetRequest.AssetRequestByStatus) = True)
                                    AND ((EmpAssetRequest.RequestedToStatus) = True)
                                    AND ((ClientMas.ClientID) =  " + ClientID + @")
                                );";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objApprovedAssetInformationRequestListInfo = JsonConvert.DeserializeObject<List<ApprovedAssetInformationRequestList>>(DataTableToJSon);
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

            return objApprovedAssetInformationRequestListInfo;
        }

        public List<ApprovedAssetInformationRequestList> getEmployeeSpecificApprovedAssetInformationRequestList(int EmployeeID, int ClientID)
        {
            List<ApprovedAssetInformationRequestList> objApprovedAssetInformationRequestListInfo = new List<ApprovedAssetInformationRequestList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = @"SELECT
                                        R.AssetRequestID,    
                                        AssetCategoryMas.AssetCatMasID,
                                        AssetCategoryMas.AssetCode AS CatAssetCode,
                                        AssetCategoryMas.AssetName AS CatAssetName,
                                        AssetMas.AssetCode,
                                        AssetMas.AssetName,
                                        R.AssetRequestCode,
                                        R.AssetRequestDate,
                                        R.AssetRequestComments,
                                        IIf(R.AssetRequestStatus = True, ""Approved"", """") AS RequestStatus,
                                        E.EmpID,
                                        E.EmpCode,
                                        E.EmpName,
                                        D.DesignationTitle,
                                        P.DepartmentTitle,
                                        PersonalInfoMas.PersonalInfoID,
                                        EmpAssetAllocation.IssueDate,
                                        CL.ClientID
                                    FROM
                                        AssetCategoryMas
                                        INNER JOIN (
                                            AssetMas
                                            INNER JOIN (
                                                (
                                                    (
                                                        DesigMas AS D
                                                        INNER JOIN (
                                                            DepMas AS P
                                                            INNER JOIN (
                                                                ClientMas AS CL
                                                                INNER JOIN (
                                                                    EmpAssetRequest AS R
                                                                    INNER JOIN EmpMas AS E ON R.AssetRequestByID = E.EmpID
                                                                ) ON CL.ClientID = E.ClientID
                                                            ) ON P.DepartmentID = E.DepartmentID
                                                        ) ON D.DesignationID = E.EmpDesignationID
                                                    )
                                                    INNER JOIN EmpAssetAllocation ON R.AssetRequestID = EmpAssetAllocation.AssetRequestID
                                                )
                                                INNER JOIN PersonalInfoMas ON E.EmpID = PersonalInfoMas.EmpID
                                            ) ON AssetMas.AssetID = EmpAssetAllocation.AssetID
                                        ) ON AssetCategoryMas.AssetCatMasID = AssetMas.AssetCatMasID
                                    WHERE
                                        (
                                            ((E.EmpID) = " + EmployeeID + @")
                                            AND ((EmpAssetAllocation.IssueDate) IS NULL)
                                            AND ((CL.ClientID) = " + ClientID + @")
                                            AND ((R.AssetRequestByStatus) = True)
                                            AND ((R.RequestedToStatus) = True)
                                            AND ((R.AssetRequestStatus) = True)
                                            AND ((R.IsActive) = True)
                                            AND ((R.IsDeleted) = False)
                                        )
                                    ORDER BY
                                        R.AssetRequestID,
                                        R.AssetRequestDate;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objApprovedAssetInformationRequestListInfo = JsonConvert.DeserializeObject<List<ApprovedAssetInformationRequestList>>(DataTableToJSon);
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

            return objApprovedAssetInformationRequestListInfo;
        }

        public SelectedAssetMasterInfo getAssetMasterInfoOfSelectedAssetRequest(int AssetRequestID)
        {
            List<SelectedAssetMasterInfo> objSelectedAssetMasterInfoList = new List<SelectedAssetMasterInfo>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = @"SELECT
                                        EmpMas.EmpID,
                                        EmpMas.EmpCode,
                                        EmpMas.EmpName,
                                        EmpMas.EmpRepManID,
                                        DesigMas.DesignationTitle,
                                        DepMas.DepartmentTitle,
                                        PersonalInfoMas.PersonalInfoID,
                                        EmpAssetRequest.AssetRequestCode,
                                        EmpAssetRequest.AssetRequestDate,
                                        EmpAssetRequest.AssetRequestComments,
                                        EmpAssetRequest.AssetRequestID
                                    FROM
                                        (
                                            (
                                                DesigMas
                                                INNER JOIN (
                                                    DepMas
                                                    INNER JOIN (
                                                        ClientMas
                                                        INNER JOIN EmpMas ON ClientMas.ClientID = EmpMas.ClientID
                                                    ) ON DepMas.DepartmentID = EmpMas.DepartmentID
                                                ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID
                                            )
                                            INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID
                                        )
                                        INNER JOIN EmpAssetRequest ON PersonalInfoMas.PersonalInfoID = EmpAssetRequest.PersonalInfoID
                                    WHERE
                                        (
                                            ((EmpAssetRequest.AssetRequestID) = " + AssetRequestID + @")
                                            AND ((EmpAssetRequest.AssetRequestStatus) = True)
                                            AND ((EmpAssetRequest.AssetRequestByStatus) = True)
                                            AND ((EmpAssetRequest.RequestedToStatus) = True)
                                        );";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objSelectedAssetMasterInfoList = JsonConvert.DeserializeObject<List<SelectedAssetMasterInfo>>(DataTableToJSon);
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

            if (objSelectedAssetMasterInfoList.Count > 0)
                return objSelectedAssetMasterInfoList[0];
            else
                return new SelectedAssetMasterInfo();

        }

        public List<AssetInformationOfAnAssetRequest> getAssetInformationOfAnAssetRequest(int AssetRequestID)
        {
            List<AssetInformationOfAnAssetRequest> objAssetInformationOfAnAssetRequestInfo = new List<AssetInformationOfAnAssetRequest>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "";
                strQuery = @"SELECT
                                EmpAssetAllocation.EmpAssetAllocationID,
                                C.AssetCatMasID,
                                C.AssetName AS AssetCategoryName,
                                A.AssetID,
                                A.AssetCode,
                                A.AssetName,
                                AssetMasMoreDetails.AssetMasMoreDetID,
                                AssetMasMoreDetails.SerialNumber,
                                AssetMasMoreDetails.ModelNumber,
                                AssetMasMoreDetails.AssetTag,
                                CurrentAssetStatus.CurrentAssetStatusName,
                                R.AssetRequestID,
                                AssetRegister.AssetRegID,
                                AssetRegister.OBalance,
                                AssetRegister.DrBalance,
                                AssetRegister.CBalance,
                                AssetRegister.TRType,
                                AssetRegister.Comments
                            FROM
                                (
                                    CurrentAssetStatus
                                    INNER JOIN (
                                        (
                                            (
                                                AssetCategoryMas AS C
                                                INNER JOIN AssetMas AS A ON C.AssetCatMasID = A.AssetCatMasID
                                            )
                                            INNER JOIN AssetMasMoreDetails ON A.AssetID = AssetMasMoreDetails.AssetID
                                        )
                                        INNER JOIN (
                                            EmpAssetRequest AS R
                                            INNER JOIN AssetRegister ON R.AssetRequestID = AssetRegister.EmpAdvanceRequestID
                                        ) ON A.AssetID = R.AssetID
                                    ) ON CurrentAssetStatus.CurrentAssetStatusID = A.CurrentAssetStatusID
                                )
                                INNER JOIN EmpAssetAllocation ON R.AssetRequestID = EmpAssetAllocation.AssetRequestID
                            WHERE
                                (
                                    ((R.AssetRequestID) = " + AssetRequestID + @")
                                    AND ((AssetRegister.TRType) = 'Dr')
                                    AND ((AssetRegister.Comments) = ""To Asset Issue"")
                                    AND ((R.IsActive) = True)
                                    AND ((R.IsDeleted) = False)
                                )
                            ORDER BY
                                EmpAssetAllocation.EmpAssetAllocationID,
                                C.AssetCatMasID,
                                A.AssetID,
                                R.AssetRequestID;";


                strQuery = @"SELECT
                                    AssetCategoryMas.AssetCatMasID,
                                    AssetCategoryMas.AssetName AS AssetCategoryName,
                                    AssetMas.AssetID,
                                    AssetMas.AssetCode,
                                    AssetMas.AssetName,
                                    AssetMasMoreDetails.SerialNumber,
                                    AssetMasMoreDetails.ModelNumber,
                                    AssetMasMoreDetails.AssetTag,
                                    EmpAssetRequestDetails.AssetRequestQty,
                                    AssetRegister.TRType,
                                    AssetRegister.Comments,
                                    EmpAssetRequest.AssetRequestID
                                FROM
                                    (
                                        (
                                            (
                                                DesigMas
                                                INNER JOIN (
                                                    DepMas
                                                    INNER JOIN (
                                                        ClientMas
                                                        INNER JOIN EmpMas ON ClientMas.ClientID = EmpMas.ClientID
                                                    ) ON DepMas.DepartmentID = EmpMas.DepartmentID
                                                ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID
                                            )
                                            INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID
                                        )
                                        INNER JOIN (
                                            EmpAssetRequest
                                            INNER JOIN (
                                                (
                                                    (
                                                        AssetCategoryMas
                                                        INNER JOIN AssetMas ON AssetCategoryMas.AssetCatMasID = AssetMas.AssetCatMasID
                                                    )
                                                    INNER JOIN AssetMasMoreDetails ON AssetMas.AssetID = AssetMasMoreDetails.AssetID
                                                )
                                                INNER JOIN EmpAssetRequestDetails ON AssetMas.AssetID = EmpAssetRequestDetails.AssetID
                                            ) ON EmpAssetRequest.AssetRequestID = EmpAssetRequestDetails.AssetRequestID
                                        ) ON PersonalInfoMas.PersonalInfoID = EmpAssetRequest.PersonalInfoID
                                    )
                                    INNER JOIN AssetRegister ON AssetMas.AssetID = AssetRegister.AssetID
                                WHERE
                                    (
                                        ((AssetRegister.TRType) = 'Dr')
                                        AND ((AssetRegister.Comments) = ""To Asset Issue"")
                                        AND ((EmpAssetRequest.AssetRequestID) = " + AssetRequestID + @")
                                        AND ((EmpAssetRequest.AssetRequestStatus) = True)
                                        AND ((EmpAssetRequest.AssetRequestByStatus) = True)
                                        AND ((EmpAssetRequest.RequestedToStatus) = True)
                                    );";

                strQuery = @"SELECT
                                    EmpAssetAllocation.EmpAssetAllocationID,
                                    AssetCategoryMas.AssetCatMasID AS AssetCatMasID,
                                    AssetCategoryMas.AssetName AS AssetCategoryName,
                                    AssetMas.AssetID,
                                    AssetMas.AssetCode,
                                    AssetMas.AssetName,
                                    AssetMasMoreDetails.SerialNumber,
                                    AssetMasMoreDetails.ModelNumber,
                                    AssetMasMoreDetails.AssetTag,
                                    EmpAssetRequestDetails.AssetRequestQty,
                                    AssetRegister.TRType,
                                    AssetRegister.Comments,
                                    EmpAssetRequest.AssetRequestID
                                FROM
                                    (
                                        (
                                            (
                                                DesigMas
                                                INNER JOIN (
                                                    DepMas
                                                    INNER JOIN (
                                                        ClientMas
                                                        INNER JOIN EmpMas ON ClientMas.ClientID = EmpMas.ClientID
                                                    ) ON DepMas.DepartmentID = EmpMas.DepartmentID
                                                ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID
                                            )
                                            INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID
                                        )
                                        INNER JOIN (
                                            EmpAssetRequest
                                            INNER JOIN (
                                                (
                                                    (
                                                        (
                                                            AssetCategoryMas
                                                            INNER JOIN AssetMas ON AssetCategoryMas.AssetCatMasID = AssetMas.AssetCatMasID
                                                        )
                                                        INNER JOIN AssetMasMoreDetails ON AssetMas.AssetID = AssetMasMoreDetails.AssetID
                                                    )
                                                    INNER JOIN AssetRegister ON AssetMas.AssetID = AssetRegister.AssetID
                                                )
                                                INNER JOIN EmpAssetRequestDetails ON AssetMas.AssetID = EmpAssetRequestDetails.AssetID
                                            ) ON EmpAssetRequest.AssetRequestID = EmpAssetRequestDetails.AssetRequestID
                                        ) ON PersonalInfoMas.PersonalInfoID = EmpAssetRequest.PersonalInfoID
                                    )
                                    INNER JOIN EmpAssetAllocation ON (
                                        EmpAssetRequestDetails.AssetID = EmpAssetAllocation.AssetID
                                    )
                                    AND (
                                        EmpAssetRequest.AssetRequestID = EmpAssetAllocation.AssetRequestID
                                    )
                                WHERE
                                    (
                                        ((AssetRegister.TRType) = 'Dr')
                                        AND ((AssetRegister.Comments) = ""To Asset Issue"")
                                        AND ((EmpAssetRequest.AssetRequestID) = " + AssetRequestID + @")
                                        AND ((EmpAssetRequest.AssetRequestStatus) = True)
                                        AND ((EmpAssetRequest.AssetRequestByStatus) = True)
                                        AND ((EmpAssetRequest.RequestedToStatus) = True)
                                    );";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAssetInformationOfAnAssetRequestInfo = JsonConvert.DeserializeObject<List<AssetInformationOfAnAssetRequest>>(DataTableToJSon);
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

            return objAssetInformationOfAnAssetRequestInfo;
        }

        public List<AssetAnalyticsInformation> getAssetAnalyticsInformation(int ClientID)
        {
            List<AssetAnalyticsInformation> objAssetAnalyticsInformationInfo = new List<AssetAnalyticsInformation>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "";
                strQuery = @"SELECT
                                E.EmpCode,
                                E.EmpName,
                                P.DepartmentTitle,
                                D.DesignationTitle,
                                C.AssetCatMasID,
                                C.AssetCode AS CatAssetCode,
                                C.AssetName AS CatAssetName,
                                A.AssetID,
                                A.AssetCode,
                                A.AssetName,
                                A.TotalQuantity,
                                A.OutstandingQuantity,
                                (
                                    SELECT
                                        Sum(IIf(IsNull(AR1.DrBalance), 0, AR1.DrBalance))
                                    FROM
                                        AssetRegister AS AR1
                                    WHERE
                                        AR1.AssetID = A.AssetID
                                        AND AR1.TRType = 'Dr'
                                ) AS IssuedQuantity,
                                EA.IssueDate,
                                EA.IssueCondition,
                                EA.IssueRemarks,
                                E.EmpID,
                                A.IsActive,
                                A.IsDeleted,
                                ClientMas.ClientID
                            FROM
                                (
                                    (
                                        DesigMas AS D
                                        INNER JOIN (
                                            DepMas AS P
                                            INNER JOIN (
                                                EmpAssetRequest AS R
                                                INNER JOIN EmpMas AS E ON R.AssetRequestByID = E.EmpID
                                            ) ON P.DepartmentID = E.DepartmentID
                                        ) ON D.DesignationID = E.EmpDesignationID
                                    )
                                    INNER JOIN (
                                        (
                                            AssetCategoryMas AS C
                                            INNER JOIN AssetMas AS A ON C.AssetCatMasID = A.AssetCatMasID
                                        )
                                        INNER JOIN EmpAssetAllocation AS EA ON A.AssetID = EA.AssetID
                                    ) ON R.AssetRequestID = EA.AssetRequestID
                                )
                                INNER JOIN ClientMas ON E.ClientID = ClientMas.ClientID
                            WHERE
                                (
                                    ((EA.IssueDate) IS NOT NULL)
                                    AND ((E.EmpID) > 1)
                                    AND ((A.IsActive) = True)
                                    AND ((A.IsDeleted) = False)
                                    AND ((EA.ReturnDate) IS NULL)
                                    AND ((ClientMas.ClientID) = " + ClientID + @")
                                )
                            ORDER BY
                                C.AssetCatMasID,
                                A.AssetID,
                                E.EmpID;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAssetAnalyticsInformationInfo = JsonConvert.DeserializeObject<List<AssetAnalyticsInformation>>(DataTableToJSon);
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

            return objAssetAnalyticsInformationInfo;
        }

        public List<ApprovedAssetInformationRequestList> getAssetAllotmentPendingRequestList(int ClientID)
        {
            List<ApprovedAssetInformationRequestList> objApprovedAssetInformationRequestListInfo = new List<ApprovedAssetInformationRequestList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = @"";
                strQuery = @"SELECT
                                EmpMas.EmpID,
                                EmpMas.EmpCode,
                                EmpMas.EmpName,
                                DepMas.DepartmentTitle,
                                DesigMas.DesignationTitle,
                                PersonalInfoMas.PersonalInfoID,
                                EmpAssetRequest.AssetRequestID,
                                EmpAssetRequest.AssetRequestCode,
                                EmpAssetRequest.AssetRequestDate,
                                EmpAssetRequest.AssetRequestComments,
                                EmpAssetRequest.RequestedDate,
                                EmpAssetRequest.RequestedTo,
                                EmpAssetRequest.RequestedToComments,
                                EmpAssetRequest.AssetRequestStatus,
                                EmpAssetRequest.AssetRequestByID,
                                EmpAssetRequest.AssetRequestByStatus,
                                EmpAssetRequest.RequestedToStatus,
                                ClientMas.ClientID
                            FROM
                                (
                                    (
                                        DesigMas
                                        INNER JOIN (
                                            DepMas
                                            INNER JOIN (
                                                ClientMas
                                                INNER JOIN EmpMas ON ClientMas.ClientID = EmpMas.ClientID
                                            ) ON DepMas.DepartmentID = EmpMas.DepartmentID
                                        ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID
                                    )
                                    INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID
                                )
                                INNER JOIN EmpAssetRequest ON PersonalInfoMas.PersonalInfoID = EmpAssetRequest.PersonalInfoID
                            WHERE
                                (
                                    ((EmpAssetRequest.AssetRequestStatus) = True)
                                    AND ((EmpAssetRequest.AssetRequestByStatus) = True)
                                    AND ((EmpAssetRequest.RequestedToStatus) = True)
                                    AND ((EmpAssetRequest.AssetAllotmentStatus) = False)
                                    AND ((ClientMas.ClientID) =  " + ClientID + @")
                                );";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objApprovedAssetInformationRequestListInfo = JsonConvert.DeserializeObject<List<ApprovedAssetInformationRequestList>>(DataTableToJSon);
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

            return objApprovedAssetInformationRequestListInfo;
        }


        public int UpdateAssetInventoryCounters(int assetID, string InventoryCounterColumnName, decimal Quantity)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = @"UPDATE AssetMas SET " + InventoryCounterColumnName + " = " + InventoryCounterColumnName + " + " + Quantity + " WHERE AssetID = " + assetID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = assetID;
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

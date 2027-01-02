using ModelStaffSync;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Text;

namespace dbStaffSync
{
    public class clsAdvanceTransaction
    {
        dbStaffSync dbStaffSync = new dbStaffSync();
        OleDbConnection conn = null;
        DataSet dtDataset;
        clsGenFunc objGenFunc = new clsGenFunc();

        public int getEmployeeAdvancePendingCount(int txtEmpID)
        {
            int intEmployeeAdvancePendingCount = 0;
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "SELECT " +
                                        " Count(EmpAdvanceRequestMas.EmpAdvanceRequestID) AS TotalPendingAdvances " +
                                    " FROM " +
                                        " ( EmpMas INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID ) " +
                                        " INNER JOIN EmpAdvanceRequestMas ON PersonalInfoMas.PersonalInfoID = EmpAdvanceRequestMas.PersonalInfoID " +
                                    " GROUP BY " +
                                        " EmpAdvanceRequestMas.AdvanceRequestStatus, EmpMas.EmpID " +
                                    " HAVING " +
                                        " ( " +
                                            " ( " +
                                                " (EmpAdvanceRequestMas.AdvanceRequestStatus) = False  " +
                                            " ) " +
                                            " AND ((EmpMas.EmpID) = " + txtEmpID + ") " +
                                        ");";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);
                if (dt.Rows.Count > 0)
                {
                    intEmployeeAdvancePendingCount = Convert.ToInt32(dt.Rows[0]["TotalPendingAdvances"]);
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

            return intEmployeeAdvancePendingCount;
        }


        public bool IsAdvanceAlreadyExist(int txtEmpPersonalInfoID)
        {
            List<AdvanceRequestStatusInfo> objAdvanceRequestStatusInfo = new List<AdvanceRequestStatusInfo>();

            try
            {
                conn = dbStaffSync.openDBConnection();
                //dtDataset = new DataSet();
                DataTable dt = new DataTable();

                string strQuery = "SELECT " +
                                        " TOP 1 AdvanceRequestStatus " +
                                    " FROM " +
                                        " EmpAdvanceRequestMas " +
                                    " WHERE " +
                                        " PersonalInfoID = " + txtEmpPersonalInfoID + " AND AdvanceRequestStatus = false " +
                                    " ORDER BY  " +
                                        " EmpAdvanceRequestID, OrderID DESC;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAdvanceRequestStatusInfo = JsonConvert.DeserializeObject<List<AdvanceRequestStatusInfo>>(DataTableToJSon);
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

            if (objAdvanceRequestStatusInfo.Count > 0)
                return objAdvanceRequestStatusInfo[0].AdvanceRequestStatus == false ? true : false;
            else
                return false;
        }

        public List<AdvanceApprovalPendingList> AdvanceFirstApprovalPendingList(int txtClientID, int txtFirstApproverID)
        {
            List<AdvanceApprovalPendingList> objAdvanceApprovalPendingList = new List<AdvanceApprovalPendingList>();

            try
            {
                conn = dbStaffSync.openDBConnection();
                //dtDataset = new DataSet();
                DataTable dt = new DataTable();

                string strQuery = "SELECT " +
                                        " ClientMas.ClientID, " +
                                        " EmpMas.EmpID AS RequesterEmpID, " +
                                        " EmpMas.EmpCode AS RequesterEmpCode, " +
                                        " EmpMas.EmpName AS RequesterEmpName, " +
                                        " DesigMas.DesignationTitle AS RequesterDesignationTitle, " +
                                        " DepMas.DepartmentTitle AS RequesterDepartmentTitle, " +
                                        " EmpAdvanceRequestMas.EmpAdvanceRequestID, " +
                                        " AdvanceTypeMas.AdvanceTypeTitle, " +
                                        " EmpAdvanceRequestMas.EmpAdvReqCode, " +
                                        " EmpAdvanceRequestMas.EmpAdvanceRequestDate, " +
                                        " EmpAdvanceRequestMas.AdvanceAmount, " +
                                        " EmpMas_1.EmpID AS ApproverEmpID1, " +
                                        " EmpMas_1.EmpCode AS ApproverEmpCode1, " +
                                        " EmpMas_1.EmpName AS ApproverEmpName1, " +
                                        " PersonalInfoMas_1.ContactNumber2 AS ApproverEmpMailID1, " +
                                        " EmpAdvanceRequestMas.RequestedToComments AS ApproverRequestedToComments1, " +
                                        " EmpMas_2.EmpID AS ApproverEmpID2, " +
                                        " EmpMas_2.EmpCode AS ApproverEmpCode2, " +
                                        " EmpMas_2.EmpName AS ApproverEmpName2, " +
                                        " PersonalInfoMas_2.ContactNumber2 AS ApproverEmpMailID2, " +
                                        " EmpAdvanceRequestMas.RequestMovedTo, " +
                                        " EmpAdvanceRequestMas.RequestMovedToComments, " +
                                        " EmpAdvanceRequestMas.AdvanceRequestStatus " +
                                    " FROM " +
                                        " AdvanceTypeMas " +
                                        " INNER JOIN ( " +
                                            " ClientMas " +
                                            " INNER JOIN ( " +
                                                " ( " +
                                                    " EmpMas AS EmpMas_2 " +
                                                    " INNER JOIN ( " +
                                                        " ( " +
                                                            " EmpMas AS EmpMas_1 " +
                                                            " INNER JOIN PersonalInfoMas AS PersonalInfoMas_1 ON EmpMas_1.EmpID = PersonalInfoMas_1.EmpID " +
                                                        " ) " +
                                                        " INNER JOIN ( " +
                                                            " ( " +
                                                                " ( " +
                                                                    " DesigMas " +
                                                                    " INNER JOIN ( " +
                                                                        " DepMas " +
                                                                        " INNER JOIN EmpMas ON DepMas.DepartmentID = EmpMas.DepartmentID " +
                                                                    " ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID " +
                                                                " ) " +
                                                                " INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID " +
                                                            " ) " +
                                                            " INNER JOIN EmpAdvanceRequestMas ON PersonalInfoMas.PersonalInfoID = EmpAdvanceRequestMas.PersonalInfoID " +
                                                        " ) ON EmpMas_1.EmpID = EmpAdvanceRequestMas.RequestedTo " +
                                                    " ) ON EmpMas_2.EmpID = EmpAdvanceRequestMas.RequestMovedTo " +
                                                " ) " +
                                                " INNER JOIN PersonalInfoMas AS PersonalInfoMas_2 ON EmpMas_2.EmpID = PersonalInfoMas_2.EmpID " +
                                            " ) ON ClientMas.ClientID = EmpMas.ClientID " +
                                        " ) ON AdvanceTypeMas.AdvanceTypeID = EmpAdvanceRequestMas.AdvanceTypeID " +
                                    " WHERE " +
                                        " ( " +
                                            " ((ClientMas.ClientID) = " + txtClientID + ") " +
                                            " AND ((EmpAdvanceRequestMas.RequestedTo) = " + txtFirstApproverID + ") " +
                                            " AND ( " +
                                                " (EmpAdvanceRequestMas.RequestedToComments) = 'Pending' OR (EmpAdvanceRequestMas.RequestedToComments) = 'In Progress'" +
                                            " ) " +
                                            " AND ( " +
                                                " (EmpAdvanceRequestMas.AdvanceRequestStatus) = False " +
                                            " ) " +
                                        " );";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAdvanceApprovalPendingList = JsonConvert.DeserializeObject<List<AdvanceApprovalPendingList>>(DataTableToJSon);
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

            if (objAdvanceApprovalPendingList.Count > 0)
                return objAdvanceApprovalPendingList;
            else
                return new List<AdvanceApprovalPendingList>();
        }

        public List<AdvanceApprovalPendingList> AdvanceSecondApprovalPendingList(int txtClientID, int txtSecondApproverID)
        {
            List<AdvanceApprovalPendingList> objAdvanceApprovalPendingList = new List<AdvanceApprovalPendingList>();

            try
            {
                conn = dbStaffSync.openDBConnection();
                //dtDataset = new DataSet();
                DataTable dt = new DataTable();

                string strQuery = "SELECT " +
                                        " ClientMas.ClientID, " +
                                        " EmpMas.EmpID AS RequesterEmpID, " +
                                        " EmpMas.EmpCode AS RequesterEmpCode, " +
                                        " EmpMas.EmpName AS RequesterEmpName, " +
                                        " DesigMas.DesignationTitle AS RequesterDesignationTitle, " +
                                        " DepMas.DepartmentTitle AS RequesterDepartmentTitle, " +
                                        " EmpAdvanceRequestMas.EmpAdvanceRequestID, " +
                                        " AdvanceTypeMas.AdvanceTypeTitle, " +
                                        " EmpAdvanceRequestMas.EmpAdvReqCode, " +
                                        " EmpAdvanceRequestMas.EmpAdvanceRequestDate, " +
                                        " EmpAdvanceRequestMas.AdvanceAmount, " +
                                        " EmpMas_1.EmpID AS ApproverEmpID1, " +
                                        " EmpMas_1.EmpCode AS ApproverEmpCode1, " +
                                        " EmpMas_1.EmpName AS ApproverEmpName1, " +
                                        " PersonalInfoMas_1.ContactNumber2 AS ApproverEmpMailID1, " +
                                        " EmpAdvanceRequestMas.RequestedToComments AS ApproverRequestedToComments1, " +
                                        " EmpMas_2.EmpID AS ApproverEmpID2, " +
                                        " EmpMas_2.EmpCode AS ApproverEmpCode2, " +
                                        " EmpMas_2.EmpName AS ApproverEmpName2, " +
                                        " PersonalInfoMas_2.ContactNumber2 AS ApproverEmpMailID2, " +
                                        " EmpAdvanceRequestMas.RequestMovedTo, " +
                                        " EmpAdvanceRequestMas.RequestMovedToComments, " +
                                        " EmpAdvanceRequestMas.AdvanceRequestStatus " +
                                    " FROM " +
                                        " AdvanceTypeMas " +
                                        " INNER JOIN ( " +
                                            " ClientMas " +
                                            " INNER JOIN ( " +
                                                " ( " +
                                                    " EmpMas AS EmpMas_2 " +
                                                    " INNER JOIN ( " +
                                                        " ( " +
                                                            " EmpMas AS EmpMas_1 " +
                                                            " INNER JOIN PersonalInfoMas AS PersonalInfoMas_1 ON EmpMas_1.EmpID = PersonalInfoMas_1.EmpID " +
                                                        " ) " +
                                                        " INNER JOIN ( " +
                                                            " ( " +
                                                                " ( " +
                                                                    " DesigMas " +
                                                                    " INNER JOIN ( " +
                                                                        " DepMas " +
                                                                        " INNER JOIN EmpMas ON DepMas.DepartmentID = EmpMas.DepartmentID " +
                                                                    " ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID " +
                                                                " ) " +
                                                                " INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID " +
                                                            " ) " +
                                                            " INNER JOIN EmpAdvanceRequestMas ON PersonalInfoMas.PersonalInfoID = EmpAdvanceRequestMas.PersonalInfoID " +
                                                        " ) ON EmpMas_1.EmpID = EmpAdvanceRequestMas.RequestedTo " +
                                                    " ) ON EmpMas_2.EmpID = EmpAdvanceRequestMas.RequestMovedTo " +
                                                " ) " +
                                                " INNER JOIN PersonalInfoMas AS PersonalInfoMas_2 ON EmpMas_2.EmpID = PersonalInfoMas_2.EmpID " +
                                            " ) ON ClientMas.ClientID = EmpMas.ClientID " +
                                        " ) ON AdvanceTypeMas.AdvanceTypeID = EmpAdvanceRequestMas.AdvanceTypeID " +
                                    " WHERE " +
                                        " ( " +
                                            " ((ClientMas.ClientID) = " + txtClientID + ") " +
                                            " AND ((EmpAdvanceRequestMas.RequestMovedTo) = " + txtSecondApproverID + ") " +
                                            " AND ( " +
                                                " (EmpAdvanceRequestMas.RequestMovedToComments) = 'Pending' OR (EmpAdvanceRequestMas.RequestMovedToComments) = 'In Progress'" +
                                            " ) " +
                                            " AND ( " +
                                                " (EmpAdvanceRequestMas.AdvanceRequestStatus) = False " +
                                            " ) " +
                                        " );";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objAdvanceApprovalPendingList = JsonConvert.DeserializeObject<List<AdvanceApprovalPendingList>>(DataTableToJSon);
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

            if (objAdvanceApprovalPendingList.Count > 0)
                return objAdvanceApprovalPendingList;
            else
                return new List<AdvanceApprovalPendingList>();
        }

        public int InsertEmpAdvanceRequestMas(int txtEmpPersonalInfoID, int txtAdvanceTypeID, bool IsActive, bool IsDeleted, DateTime txtEmpAdvanceRequestDate, string txtEmpAdvanceRequestComments, int txtRequestedTo, DateTime txtRequestedToDate,
            bool RequestedToStatus, string txtRequestedToComments, int RequestMovedTo, DateTime txtRequestMovedToDate, bool txtRequestMovedToStatus, string txtRequestMovedToComments, DateTime txtRequestApprovalDate,
            bool AdvanceRequestStatus, decimal txtAdvanceAmount, decimal txtAdvanceTenure, decimal AdvanceInstallment, DateTime txtAdvanceStartDate, DateTime AdvanceEndDate)
        {
            int affectedRows = 0;
            try
            {

                Response<int> maxRowCount = objGenFunc.getMaxRowCount("EmpAdvanceRequestMas", "EmpAdvanceRequestID");

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO EmpAdvanceRequestMas (EmpAdvanceRequestID, EmpAdvReqCode, PersonalInfoID, AdvanceTypeID, IsActive, IsDeleted, EmpAdvanceRequestDate, EmpAdvanceRequestComments, RequestedTo, RequestedToDate, RequestedToStatus, RequestedToComments, RequestMovedTo, RequestMovedToDate, RequestMovedToStatus, RequestMovedToComments, RequestApprovalDate, AdvanceRequestStatus, OrderID, AdvanceAmount, AdvanceTenure, AdvanceInstallment, AdvanceStartDate, AdvanceEndDate) VALUES " +
                 "(" + maxRowCount.Data + ",'" + "ADV-REQ-" + (maxRowCount.Data).ToString().PadLeft(4, '0').Trim() + "', " + txtEmpPersonalInfoID + "," + txtAdvanceTypeID + ", " + IsActive + ", " + IsDeleted + ", '" + txtEmpAdvanceRequestDate.ToString("dd-MMM-yyyy") + "', 'Advance Request', " + txtRequestedTo + ", '" + txtRequestedToDate.ToString("dd-MMM-yyyy") + "', " + RequestedToStatus + ", " +
                 "'" + txtRequestedToComments + "', " + RequestMovedTo + ", '" + txtRequestMovedToDate.ToString("dd-MMM-yyyy") + "', " + txtRequestMovedToStatus + ", '" + txtRequestMovedToComments + "', '" + txtRequestApprovalDate.ToString("dd-MMM-yyyy") + "', " +
                 "" + AdvanceRequestStatus + ", " + maxRowCount.Data + ", " + txtAdvanceAmount + ", " + txtAdvanceTenure + ", " + AdvanceInstallment + ", '" + txtAdvanceStartDate.ToString("dd-MMM-yyyy") + "', '" + AdvanceEndDate.ToString("dd-MMM-yyyy") + "')";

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

        public int UpdateEmpAdvanceRequestMas(int EmpAdvanceRequestID, int txtEmpPersonalInfoID, bool IsActive, bool IsDeleted, int txtAdvanceTypeID, DateTime txtEmpAdvanceRequestDate, string txtEmpAdvanceRequestComments, int txtRequestedTo, DateTime txtRequestedToDate,
        bool RequestedToStatus, string txtRequestedToComments, int RequestMovedTo, DateTime txtRequestMovedToDate, bool txtRequestMovedToStatus, string txtRequestMovedToComments, DateTime txtRequestApprovalDate,
        bool AdvanceRequestStatus, decimal txtAdvanceAmount, decimal txtAdvanceTenure, decimal txtAdvanceInstallment, DateTime txtAdvanceStartDate, DateTime txtAdvanceEndDate)
        {
            int affectedRows = 0;
            try
            {

                Response<int> maxRowCount = objGenFunc.getMaxRowCount("AdvanceTypeMas", "AdvanceTypeID");

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE EmpAdvanceRequestMas " +
                                        " SET " +
                                            " PersonalInfoID = " + txtEmpPersonalInfoID + ", " +
                                            " AdvanceTypeID = " + txtAdvanceTypeID + ", " +
                                            " IsActive = " + IsActive + ", " +
                                            " IsDeleted = " + IsDeleted + ", " +
                                            " EmpAdvanceRequestDate = #" + txtEmpAdvanceRequestDate.ToString("dd-MMM-yyyy") + "#, " +
                                            " EmpAdvanceRequestComments = '" + txtEmpAdvanceRequestComments + "', " +
                                            " RequestedTo = " + txtRequestedTo + ", " +
                                            " RequestedToDate = #" + txtRequestedToDate.ToString("dd-MMM-yyyy") + "#, " +
                                            " RequestedToStatus = " + RequestedToStatus + ", " +
                                            " RequestedToComments = '" + txtRequestedToComments + "', " +
                                            " RequestMovedTo = " + txtRequestedTo + ", " +
                                            " RequestMovedToDate = #" + txtRequestMovedToDate.ToString("dd-MMM-yyyy") + "#, " +
                                            " RequestMovedToStatus = " + txtRequestMovedToStatus + ", " +
                                            " RequestMovedToComments = '" + txtRequestMovedToComments + "', " +
                                            " RequestApprovalDate = #" + txtRequestApprovalDate.ToString("dd-MMM-yyyy") + "#, " +
                                            " AdvanceRequestStatus = " + AdvanceRequestStatus + ", " +
                                            " AdvanceAmount = " + txtAdvanceAmount + ", " +
                                            " AdvanceTenure = " + txtAdvanceTenure + ", " +
                                            " AdvanceInstallment = " + txtAdvanceInstallment + ", " +
                                            " AdvanceStartDate = #" + txtAdvanceStartDate.ToString("dd-MMM-yyyy") + "#, " +
                                            " AdvanceEndDate = #" + txtAdvanceEndDate.ToString("dd-MMM-yyyy") + "# " +
                                        " WHERE " +
                                            " EmpAdvanceRequestID = " + EmpAdvanceRequestID + "";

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

        public int DeleteEmpAdvanceRequestMas(int txtEmpAdvanceRequestID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "DELETE * FROM EmpAdvanceRequestMas WHERE EmpAdvanceRequestID = " + txtEmpAdvanceRequestID.ToString().Trim();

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

        public int UpdateFirstApproverStatus(int txtEmpAdvanceRequestID, int FirstApproverID, string txtRequestedToComments, DateTime RequestedToDate)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE EmpAdvanceRequestMas " +
                                          " SET " +
                                                " RequestedTo = " + FirstApproverID + ", " +
                                                " RequestedToComments = '" + txtRequestedToComments + "', " +
                                                " RequestedToDate = #" + RequestedToDate.ToString("dd-MMM-yyyy") + "# " +
                                            " WHERE " +
                                                " EmpAdvanceRequestID = " + txtEmpAdvanceRequestID;

                if (txtRequestedToComments == "Approved")
                    strQuery = "UPDATE EmpAdvanceRequestMas " +
                                          " SET " +
                                                " RequestMovedTo = " + FirstApproverID + ", " +
                                                " RequestedToComments = '" + txtRequestedToComments + "', " +
                                                " RequestedToDate = #" + RequestedToDate.ToString("dd-MMM-yyyy") + "#, " +
                                                " RequestedToStatus = True " +
                                            " WHERE " +
                                                " EmpAdvanceRequestID = " + txtEmpAdvanceRequestID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = txtEmpAdvanceRequestID;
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

        public int UpdateSecondApproverStatus(int txtEmpAdvanceRequestID, int SecondApproverID, string txtRequestMovedToComments, DateTime RequestMovedToDate)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE EmpAdvanceRequestMas " +
                                          " SET " +
                                                " RequestMovedTo = " + SecondApproverID + ", " +
                                                " RequestMovedToComments = '" + txtRequestMovedToComments + "', " +
                                                " RequestMovedToDate = #" + RequestMovedToDate.ToString("dd-MMM-yyyy") + "# " +
                                            " WHERE " +
                                                " EmpAdvanceRequestID = " + txtEmpAdvanceRequestID;

                if (txtRequestMovedToComments == "Approved")
                    strQuery = "UPDATE EmpAdvanceRequestMas " +
                                          " SET " +
                                                " RequestMovedTo = " + SecondApproverID + ", " +
                                                " RequestMovedToComments = '" + txtRequestMovedToComments + "', " +
                                                " RequestMovedToDate = #" + RequestMovedToDate.ToString("dd-MMM-yyyy") + "#, " +
                                                " RequestApprovalDate = #" + DateTime.Today.ToString("dd-MMM-yyyy") + "#, " +
                                                " RequestMovedToStatus = True " +
                                            " WHERE " +
                                                " EmpAdvanceRequestID = " + txtEmpAdvanceRequestID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = txtEmpAdvanceRequestID;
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

        public int RejectOrCancleApproverStatus(int txtEmpAdvanceRequestID, string CancelOrRejectedComments, DateTime CancelOrRejectionDate)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE EmpAdvanceRequestMas " +
                                          " SET " +
                                                " RequestedToComments = '" + CancelOrRejectedComments + "', " +
                                                " RequestedToDate = #" + CancelOrRejectionDate.ToString("dd-MMM-yyyy") + "# " +
                                                " RequestedToStatus = false, " +
                                                " RequestMovedToComments = '" + CancelOrRejectedComments + "', " +
                                                " RequestedToDate = #" + CancelOrRejectionDate.ToString("dd-MMM-yyyy") + "# " +
                                                " RequestMovedToStatus = false, " +
                                                " AdvanceRequestStatus = true " +
                                            " WHERE " +
                                                " EmpAdvanceRequestID = " + txtEmpAdvanceRequestID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = txtEmpAdvanceRequestID;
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

        public int CloseEmployeeSpecificAdvanceRequest(int txtEmpAdvanceRequestID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE EmpAdvanceRequestMas " +
                                          " SET " +
                                                " AdvanceRequestStatus = true" +
                                            " WHERE " +
                                                " EmpAdvanceRequestID = " + txtEmpAdvanceRequestID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = txtEmpAdvanceRequestID;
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

        public int InsertAdvanceTransaction(string txtEmpAdvReqCode, int EmpAdvanceRequestID, DateTime txtAdvanceDate, decimal txtOBalance, decimal txtCrBalance, decimal txtDrBalance, decimal txtCBalance, string txtTRType, string txtComments, int txtEmpSalID)
        {
            int affectedRows = 0;
            try
            {
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("EmpAdvanceDetails", "EmpAdvanceRecoveryID");
                Response<int> OrderID = objGenFunc.getMaxRowCount("EmpAdvanceDetails", "OrderID");

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO EmpAdvanceDetails (EmpAdvanceRecoveryID, EmpAdvReqCode, EmpAdvanceRequestID, AdvanceDate, OBalance, CrBalance, DrBalance, CBalance, TRType, Comments, OrderID, EmpSalID) VALUES " +
                 "(" + maxRowCount.Data + ",'" + txtEmpAdvReqCode + "', " + EmpAdvanceRequestID + ", '" + txtAdvanceDate.ToString("dd-MMM-yyyy") + "', " + txtOBalance + ", " + txtCrBalance + ", " + txtDrBalance + ", " + txtCBalance + ", '" + txtTRType + "', '" + txtComments + "', " + OrderID.Data + ", " + txtEmpSalID + ")";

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

        public int DeleteAdvanceTransaction(int txtEmpAdvanceRecoveryID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "DELETE * FROM EmpAdvanceDetails WHERE  EmpAdvanceRecoveryID = " + txtEmpAdvanceRecoveryID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = txtEmpAdvanceRecoveryID;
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


        /// <summary>
        /// Returns the employee's active advance requests that have not yet completed
        /// the approval workflow. Rejected/cancelled requests are excluded because the
        /// existing StaffSync workflow sets AdvanceRequestStatus = True for those requests.
        /// </summary>
        /// <summary>
        /// Returns active, incomplete advance requests for the employee, including
        /// both approver identities and their employee details from EmpMas.
        /// RequestedTo is the first approver; RequestMovedTo is the second approver.
        /// </summary>
        public List<EmployeePendingAdvanceRequest> GetEmployeePendingAdvanceRequests(int employeeID)
        {
            if (employeeID <= 0)
                return new List<EmployeePendingAdvanceRequest>();

            OleDbConnection connection = null;
            try
            {
                connection = dbStaffSync.openDBConnection();

                // Use correlated lookups so missing approver rows do not remove the
                // employee's request (unlike INNER JOINs). The approver IDs are read
                // directly from EmpAdvanceRequestMas, not inferred from status flags.
                const string query =
                    "SELECT " +
                        " R.EmpAdvanceRequestID, " +
                        " R.EmpAdvReqCode, " +
                        " R.EmpAdvanceRequestDate, " +
                        " A.AdvanceTypeTitle, " +
                        " R.AdvanceAmount, " +
                        " R.AdvanceTenure, " +
                        " R.AdvanceInstallment, " +
                        " R.AdvanceStartDate, " +
                        " R.AdvanceEndDate, " +
                        " R.RequestedToStatus, " +
                        " R.RequestedToComments, " +
                        " R.RequestMovedToStatus, " +
                        " R.RequestMovedToComments, " +
                        " R.RequestedTo AS FirstApproverID, " +
                        " R.RequestMovedTo AS SecondApproverID, " +
                        " (SELECT TOP 1 E1.EmpCode FROM EmpMas AS E1 WHERE E1.EmpID = R.RequestedTo) AS FirstApproverEmployeeCode, " +
                        " (SELECT TOP 1 E1.EmpName FROM EmpMas AS E1 WHERE E1.EmpID = R.RequestedTo) AS FirstApproverEmployeeName, " +
                        " (SELECT TOP 1 D1.DesignationTitle FROM (EmpMas AS E1 INNER JOIN DesigMas AS D1 ON E1.EmpDesignationID = D1.DesignationID) WHERE E1.EmpID = R.RequestedTo) AS FirstApproverDesignationTitle, " +
                        " (SELECT TOP 1 E2.EmpCode FROM EmpMas AS E2 WHERE E2.EmpID = R.RequestMovedTo) AS SecondApproverEmployeeCode, " +
                        " (SELECT TOP 1 E2.EmpName FROM EmpMas AS E2 WHERE E2.EmpID = R.RequestMovedTo) AS SecondApproverEmployeeName, " +
                        " (SELECT TOP 1 D2.DesignationTitle FROM (EmpMas AS E2 INNER JOIN DesigMas AS D2 ON E2.EmpDesignationID = D2.DesignationID) WHERE E2.EmpID = R.RequestMovedTo) AS SecondApproverDesignationTitle " +
                    " FROM " +
                        " ((EmpMas AS RE INNER JOIN PersonalInfoMas AS PI ON RE.EmpID = PI.EmpID) " +
                        " INNER JOIN EmpAdvanceRequestMas AS R ON PI.PersonalInfoID = R.PersonalInfoID) " +
                        " INNER JOIN AdvanceTypeMas AS A ON A.AdvanceTypeID = R.AdvanceTypeID " +
                    " WHERE " +
                        " RE.EmpID = ? " +
                        " AND R.IsActive = True " +
                        " AND R.IsDeleted = False " +
                        " AND R.AdvanceRequestStatus = False " +
                        " AND (R.RequestedToStatus = False OR R.RequestMovedToStatus = False) " +
                    " ORDER BY R.EmpAdvanceRequestDate DESC, R.EmpAdvanceRequestID DESC";

                using (OleDbCommand command = connection.CreateCommand())
                {
                    command.CommandType = CommandType.Text;
                    command.CommandText = query;
                    command.Parameters.Add("?", OleDbType.Integer).Value = employeeID;

                    DataTable table = new DataTable();
                    using (OleDbDataAdapter adapter = new OleDbDataAdapter(command))
                    {
                        adapter.Fill(table);
                    }

                    string json = JsonConvert.SerializeObject(table);
                    return JsonConvert.DeserializeObject<List<EmployeePendingAdvanceRequest>>(json)
                        ?? new List<EmployeePendingAdvanceRequest>();
                }
            }
            finally
            {
                if (connection != null)
                    dbStaffSync.closeDBConnection();
            }
        }

        public List<EmployeeSpecificAdvanceInformation> EmployeeSpecificAdvanceInformation(int txtEmpID, int txtAdvanceID)
        {
            List<EmployeeSpecificAdvanceInformation> objEmployeeSpecificAdvanceInformation = new List<EmployeeSpecificAdvanceInformation>();

            try
            {
                conn = dbStaffSync.openDBConnection();
                //dtDataset = new DataSet();
                DataTable dt = new DataTable();

                string strQuery = "SELECT " +
                                        "EmpMas.EmpID, " +
                                        "EmpMas.EmpCode, " +
                                        "EmpMas.EmpName, " +
                                        "DesigMas.DesignationTitle, " +
                                        "DepMas.DepartmentTitle, " +
                                        "PersonalInfoMas.PersonalInfoID, " +
                                        "PersonalInfoMas.ContactNumber2, " +
                                        "EmpAdvanceRequestMas.EmpAdvanceRequestID, " +
                                        "EmpAdvanceRequestMas.EmpAdvReqCode, " +
                                        "AdvanceTypeMas.AdvanceTypeID, " +
                                        "AdvanceTypeMas.AdvanceTypeTitle, " +
                                        "EmpAdvanceRequestMas.AdvanceAmount, " +
                                        "EmpAdvanceRequestMas.AdvanceInstallment, " +
                                        "EmpAdvanceRequestMas.AdvanceStartDate, " +
                                        "EmpAdvanceRequestMas.AdvanceEndDate, " +
                                        "EmpAdvanceRequestMas.RequestedToStatus, " +
                                        "EmpAdvanceRequestMas.RequestedToComments, " +
                                        "EmpAdvanceRequestMas.RequestMovedToStatus, " +
                                        "EmpAdvanceRequestMas.RequestMovedToComments, " +
                                        "EmpAdvanceRequestMas.RequestApprovalDate, " +
                                        "EmpAdvanceRequestMas.AdvanceRequestStatus, " +
                                        "( " +
                                            " SELECT " +
                                                " TOP 1 AdvanceDate " +
                                            " FROM " +
                                                " EmpAdvanceDetails AS d " +
                                            " WHERE " +
                                                " d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                                            " ORDER BY " +
                                                " d.EmpAdvanceRecoveryID DESC " +
                                        " ) AS LastRepayDate, " +
                                        " ( " +
                                            " SELECT " +
                                                " TOP 1 CBalance " +
                                            " FROM " +
                                                " EmpAdvanceDetails AS d " +
                                            " WHERE " +
                                                " d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                                            " ORDER BY " +
                                                " d.EmpAdvanceRecoveryID DESC " +
                                        " ) AS CBalance, " +
                                        " ( " +
                                            " SELECT " +
                                                " TOP 1 CBalance " +
                                            " FROM " +
                                                " EmpAdvanceDetails AS d " +
                                            " WHERE " +
                                                " d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                                            " ORDER BY " +
                                                " d.EmpAdvanceRecoveryID DESC " +
                                        " ) AS RePaymentBalance " +
                                    " FROM " +
                                        " ( " +
                                            " (  " +
                                                " DesigMas " +
                                                " INNER JOIN( " +
                                                    " DepMas " +
                                                    " INNER JOIN EmpMas ON DepMas.DepartmentID = EmpMas.DepartmentID " +
                                                " ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID " +
                                            " ) " +
                                            " INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID " +
                                        " ) " +
                                        " INNER JOIN( " +
                                            " AdvanceTypeMas " +
                                            " INNER JOIN EmpAdvanceRequestMas ON AdvanceTypeMas.AdvanceTypeID = EmpAdvanceRequestMas.AdvanceTypeID " +
                                        " ) ON PersonalInfoMas.PersonalInfoID = EmpAdvanceRequestMas.PersonalInfoID " +
                                    " WHERE " +
                                        " ( " +
                                            " ((EmpMas.EmpID) = " + txtEmpID + ") " +
                                            " AND (  " +
                                                " (EmpAdvanceRequestMas.AdvanceRequestStatus) = False " +
                                            " ) " +
                                            " AND ( " +
                                                " ( " +
                                                    " ( " +
                                                        " SELECT " +
                                                            " TOP 1 CBalance " +
                                                        " FROM " +
                                                            " EmpAdvanceDetails AS d " +
                                                        " WHERE " +
                                                            " d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                                                        " ORDER BY " +
                                                            " d.EmpAdvanceRecoveryID DESC " +
                                                    " ) " +
                                                " ) > 0 " +
                                            " ) " +
                                            " AND((EmpAdvanceRequestMas.IsActive) = True) " +
                                            " AND((EmpAdvanceRequestMas.IsDeleted) = False) " +
                                        " ) " +
                                    " ORDER BY " +
                                        " EmpAdvanceRequestMas.EmpAdvanceRequestID DESC;";

                if (txtEmpID != 0 && (txtAdvanceID != 0 && txtAdvanceID != -1))
                    strQuery = "SELECT " +
                                                            "EmpMas.EmpID, " +
                                                            "EmpMas.EmpCode, " +
                                                            "EmpMas.EmpName, " +
                                                            "DesigMas.DesignationTitle, " +
                                                            "DepMas.DepartmentTitle, " +
                                                            "PersonalInfoMas.PersonalInfoID, " +
                                                            "PersonalInfoMas.ContactNumber2, " +
                                                            "EmpAdvanceRequestMas.EmpAdvanceRequestID, " +
                                                            "EmpAdvanceRequestMas.EmpAdvReqCode, " +
                                                            "AdvanceTypeMas.AdvanceTypeID, " +
                                                            "AdvanceTypeMas.AdvanceTypeTitle, " +
                                                            "EmpAdvanceRequestMas.AdvanceAmount, " +
                                                            "EmpAdvanceRequestMas.AdvanceInstallment, " +
                                                            "EmpAdvanceRequestMas.AdvanceStartDate, " +
                                                            "EmpAdvanceRequestMas.AdvanceEndDate, " +
                                                            "EmpAdvanceRequestMas.RequestedToStatus, " +
                                        "EmpAdvanceRequestMas.RequestedToComments, " +
                                        "EmpAdvanceRequestMas.RequestMovedToStatus, " +
                                        "EmpAdvanceRequestMas.RequestMovedToComments, " +
                                        "EmpAdvanceRequestMas.RequestApprovalDate, " +
                                        "EmpAdvanceRequestMas.AdvanceRequestStatus, " +
                                                            "( " +
                                                                " SELECT " +
                                                                    " TOP 1 AdvanceDate " +
                                                                " FROM " +
                                                                    " EmpAdvanceDetails AS d " +
                                                                " WHERE " +
                                                                    " d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                                                                " ORDER BY " +
                                                                    " d.EmpAdvanceRecoveryID DESC " +
                                                            " ) AS LastRepayDate, " +
                                                            " ( " +
                                                                " SELECT " +
                                                                    " TOP 1 CBalance " +
                                                                " FROM " +
                                                                    " EmpAdvanceDetails AS d " +
                                                                " WHERE " +
                                                                    " d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                                                                " ORDER BY " +
                                                                    " d.EmpAdvanceRecoveryID DESC " +
                                                            " ) AS CBalance, " +
                                                            " ( " +
                                                                " SELECT " +
                                                                    " TOP 1 CBalance " +
                                                                " FROM " +
                                                                    " EmpAdvanceDetails AS d " +
                                                                " WHERE " +
                                                                    " d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                                                                " ORDER BY " +
                                                                    " d.EmpAdvanceRecoveryID DESC " +
                                                            " ) AS RePaymentBalance " +
                                                        " FROM " +
                                                            " ( " +
                                                                " (  " +
                                                                    " DesigMas " +
                                                                    " INNER JOIN( " +
                                                                        " DepMas " +
                                                                        " INNER JOIN EmpMas ON DepMas.DepartmentID = EmpMas.DepartmentID " +
                                                                    " ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID " +
                                                                " ) " +
                                                                " INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID " +
                                                            " ) " +
                                                            " INNER JOIN( " +
                                                                " AdvanceTypeMas " +
                                                                " INNER JOIN EmpAdvanceRequestMas ON AdvanceTypeMas.AdvanceTypeID = EmpAdvanceRequestMas.AdvanceTypeID " +
                                                            " ) ON PersonalInfoMas.PersonalInfoID = EmpAdvanceRequestMas.PersonalInfoID " +
                                                        " WHERE " +
                                                            " ( " +
                                                                " ((EmpMas.EmpID) = " + txtEmpID + ") " +
                                                                " AND ((EmpAdvanceRequestMas.EmpAdvanceRequestID) = " + txtAdvanceID + ") " +
                                                                " AND (  " +
                                                                    " (EmpAdvanceRequestMas.AdvanceRequestStatus) = False " +
                                                                " ) " +
                                                                " AND ( " +
                                                                    " ( " +
                                                                        " ( " +
                                                                            " SELECT " +
                                                                                " TOP 1 CBalance " +
                                                                            " FROM " +
                                                                                " EmpAdvanceDetails AS d " +
                                                                            " WHERE " +
                                                                                " d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                                                                            " ORDER BY " +
                                                                                " d.EmpAdvanceRecoveryID DESC " +
                                                                        " ) " +
                                                                    " ) > 0 " +
                                                                " ) " +
                                                                " AND((EmpAdvanceRequestMas.IsActive) = True) " +
                                                                " AND((EmpAdvanceRequestMas.IsDeleted) = False) " +
                                                            " ) " +
                                                        " ORDER BY " +
                                                            " EmpAdvanceRequestMas.EmpAdvanceRequestID DESC;";


                if (txtEmpID == 0 && txtAdvanceID == 0)
                    strQuery = "SELECT " +
                                    " EmpMas.EmpID, " +
                                    " EmpMas.EmpCode, " +
                                    " EmpMas.EmpName, " +
                                    " DesigMas.DesignationTitle, " +
                                    " DepMas.DepartmentTitle, " +
                                    " PersonalInfoMas.PersonalInfoID, " +
                                    " PersonalInfoMas.ContactNumber2, " +
                                    " EmpAdvanceRequestMas.EmpAdvanceRequestID, " +
                                    " EmpAdvanceRequestMas.EmpAdvReqCode, " +
                                    " AdvanceTypeMas.AdvanceTypeID, " +
                                    " AdvanceTypeMas.AdvanceTypeTitle, " +
                                    " EmpAdvanceRequestMas.AdvanceAmount, " +
                                    " EmpAdvanceRequestMas.AdvanceInstallment, " +
                                    " EmpAdvanceRequestMas.AdvanceStartDate, " +
                                    " EmpAdvanceRequestMas.AdvanceEndDate, " +
                                    " EmpAdvanceRequestMas.AdvanceRequestStatus, " +
                                    " ( " +
                                        " SELECT " +
                                            " TOP 1 AdvanceDate " +
                                        " FROM " +
                                            " EmpAdvanceDetails AS d " +
                                        " WHERE " +
                                            " d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                                        " ORDER BY " +
                                            " d.EmpAdvanceRecoveryID DESC " +
                                    " ) AS LastRepayDate, " +
                                    " ( " +
                                        " SELECT " +
                                            " TOP 1 CBalance " +
                                        " FROM " +
                                            " EmpAdvanceDetails AS d " +
                                        " WHERE " +
                                            " d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                                        " ORDER BY " +
                                            " d.EmpAdvanceRecoveryID DESC " +
                                    " ) AS CBalance, " +
                                    " ( " +
                                        " SELECT " +
                                            " TOP 1 CBalance " +
                                        " FROM " +
                                            " EmpAdvanceDetails AS d " +
                                        " WHERE " +
                                            " d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                                        " ORDER BY " +
                                            " d.EmpAdvanceRecoveryID DESC " +
                                    " ) AS RePaymentBalance " +
                                " FROM " +
                                    " (" +
                                        " (" +
                                            " DesigMas " +
                                            " INNER JOIN ( " +
                                                " DepMas " +
                                                " INNER JOIN EmpMas ON DepMas.DepartmentID = EmpMas.DepartmentID " +
                                            " ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID " +
                                        " ) " +
                                        " INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID " +
                                    " ) " +
                                    " INNER JOIN ( " +
                                        " AdvanceTypeMas " +
                                        " INNER JOIN EmpAdvanceRequestMas ON AdvanceTypeMas.AdvanceTypeID = EmpAdvanceRequestMas.AdvanceTypeID " +
                                    " ) ON PersonalInfoMas.PersonalInfoID = EmpAdvanceRequestMas.PersonalInfoID " +
                                " WHERE " +
                                    " ( " +
                                        " ( " +
                                            " (EmpAdvanceRequestMas.AdvanceRequestStatus) = False " +
                                        " ) " +
                                        " AND ( " +
                                            " ( " +
                                                " ( " +
                                                    " SELECT " +
                                                        " TOP 1 CBalance " +
                                                    " FROM " +
                                                        " EmpAdvanceDetails AS d " +
                                                    " WHERE " +
                                                        " d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                                                    " ORDER BY " +
                                                        " d.EmpAdvanceRecoveryID DESC " +
                                                " ) " +
                                            " ) > 0 " +
                                        " ) " +
                                        " AND ((EmpAdvanceRequestMas.IsActive) = True) " +
                                        " AND ((EmpAdvanceRequestMas.IsDeleted) = False) " +
                                    " ) " +
                                " ORDER BY " +
                                    " EmpMas.EmpID, EmpAdvanceRequestMas.EmpAdvanceRequestID ASC;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objEmployeeSpecificAdvanceInformation = JsonConvert.DeserializeObject<List<EmployeeSpecificAdvanceInformation>>(DataTableToJSon);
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

            if (objEmployeeSpecificAdvanceInformation.Count > 0)
                return objEmployeeSpecificAdvanceInformation;
            else
                return new List<EmployeeSpecificAdvanceInformation>();
        }

        /// <summary>
        /// Returns all active, non-deleted advance requests for one employee.
        /// Includes closed requests and requests whose outstanding balance is zero.
        /// This is intended for dashboard history; keep
        /// EmployeeSpecificAdvanceInformation(...) for open-advance selection.
        /// </summary>
        public List<EmployeeSpecificAdvanceInformation> GetEmployeeAllAdvanceInformation(int employeeID)
        {
            List<EmployeeSpecificAdvanceInformation> result =
                new List<EmployeeSpecificAdvanceInformation>();

            if (employeeID <= 0)
                return result;

            try
            {
                conn = dbStaffSync.openDBConnection();
                DataTable dt = new DataTable();

                string strQuery =
                    "SELECT " +
                        "EmpMas.EmpID, " +
                        "EmpMas.EmpCode, " +
                        "EmpMas.EmpName, " +
                        "DesigMas.DesignationTitle, " +
                        "DepMas.DepartmentTitle, " +
                        "PersonalInfoMas.PersonalInfoID, " +
                        "PersonalInfoMas.ContactNumber2, " +
                        "EmpAdvanceRequestMas.EmpAdvanceRequestID, " +
                        "EmpAdvanceRequestMas.EmpAdvReqCode, " +
                        "AdvanceTypeMas.AdvanceTypeID, " +
                        "AdvanceTypeMas.AdvanceTypeTitle, " +
                        "EmpAdvanceRequestMas.AdvanceAmount, " +
                        "EmpAdvanceRequestMas.AdvanceInstallment, " +
                        "EmpAdvanceRequestMas.AdvanceStartDate, " +
                        "EmpAdvanceRequestMas.AdvanceEndDate, " +
                        "EmpAdvanceRequestMas.RequestedToStatus, " +
                        "EmpAdvanceRequestMas.RequestedToComments, " +
                        "EmpAdvanceRequestMas.RequestMovedToStatus, " +
                        "EmpAdvanceRequestMas.RequestMovedToComments, " +
                        "EmpAdvanceRequestMas.RequestApprovalDate, " +
                        "EmpAdvanceRequestMas.AdvanceRequestStatus, " +
                        // Latest repayment date
                        "(SELECT TOP 1 AdvanceDate " +
                            "FROM EmpAdvanceDetails AS d " +
                            "WHERE d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                            "ORDER BY d.EmpAdvanceRecoveryID DESC) AS LastRepayDate, " +
                        // Latest outstanding balance
                        "(SELECT TOP 1 CBalance " +
                            "FROM EmpAdvanceDetails AS d " +
                            "WHERE d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                            "ORDER BY d.EmpAdvanceRecoveryID DESC) AS CBalance, " +
                        // Latest repayment balance
                        "(SELECT TOP 1 CBalance " +
                            "FROM EmpAdvanceDetails AS d " +
                            "WHERE d.EmpAdvanceRequestID = EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                            "ORDER BY d.EmpAdvanceRecoveryID DESC) AS RePaymentBalance " +
                    "FROM " +
                        "((DesigMas INNER JOIN " +
                            "(DepMas INNER JOIN EmpMas " +
                                "ON DepMas.DepartmentID = EmpMas.DepartmentID) " +
                            "ON DesigMas.DesignationID = EmpMas.EmpDesignationID) " +
                            "INNER JOIN PersonalInfoMas " +
                                "ON EmpMas.EmpID = PersonalInfoMas.EmpID) " +
                        "INNER JOIN " +
                            "(AdvanceTypeMas INNER JOIN EmpAdvanceRequestMas " +
                                "ON AdvanceTypeMas.AdvanceTypeID = EmpAdvanceRequestMas.AdvanceTypeID) " +
                            "ON PersonalInfoMas.PersonalInfoID = EmpAdvanceRequestMas.PersonalInfoID " +
                    "WHERE " +
                        "EmpMas.EmpID = ? " +
                        "AND EmpAdvanceRequestMas.IsActive = True " +
                        "AND EmpAdvanceRequestMas.IsDeleted = False " +
                    "ORDER BY EmpAdvanceRequestMas.EmpAdvanceRequestID DESC;";

                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = strQuery;
                    cmd.Parameters.Add("?", OleDbType.Integer).Value = employeeID;

                    using (OleDbDataAdapter da = new OleDbDataAdapter(cmd))
                    {
                        da.Fill(dt);
                    }
                }

                string dataTableToJson = JsonConvert.SerializeObject(dt);
                result = JsonConvert.DeserializeObject<List<EmployeeSpecificAdvanceInformation>>(dataTableToJson)
                    ?? new List<EmployeeSpecificAdvanceInformation>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "GetEmployeeAllAdvanceInformation failed for employee {0}: {1}",
                    employeeID, ex);
                result = new List<EmployeeSpecificAdvanceInformation>();
            }
            finally
            {
                if (conn != null)
                    conn = dbStaffSync.closeDBConnection();
            }

            return result;
        }


        public List<EmployeeSpecificAdvanceStatemetns> EmployeeSpecificAdvanceStatemetns(int txtEmpAdvanceRequestID)
        {
            List<EmployeeSpecificAdvanceStatemetns> objEmployeeSpecificAdvanceStatemetns = new List<EmployeeSpecificAdvanceStatemetns>();

            try
            {
                conn = dbStaffSync.openDBConnection();
                //dtDataset = new DataSet();
                DataTable dt = new DataTable();

                string strQuery = "SELECT " +
                                        " EmpAdvanceDetails.EmpAdvanceRecoveryID, " +
                                        " EmpAdvanceDetails.AdvanceDate, " +
                                        " EmpAdvanceDetails.OBalance, " +
                                        " EmpAdvanceDetails.CrBalance, " +
                                        " EmpAdvanceDetails.DrBalance, " +
                                        " EmpAdvanceDetails.CBalance, " +
                                        " EmpAdvanceDetails.TRType, " +
                                        " EmpAdvanceDetails.Comments, " +
                                         " EmpAdvanceDetails.OrderID, " +
                                        " EmpAdvanceDetails.EmpSalID, " +
                                        " EmpAdvanceRequestMas.EmpAdvanceRequestID " +
                                    " FROM " +
                                        " EmpAdvanceRequestMas " +
                                        " INNER JOIN EmpAdvanceDetails ON EmpAdvanceRequestMas.EmpAdvanceRequestID = EmpAdvanceDetails.EmpAdvanceRequestID " +
                                    " WHERE " +
                                        " EmpAdvanceRequestMas.EmpAdvanceRequestID =  " + txtEmpAdvanceRequestID +
                                    " ORDER BY " +
                                        " EmpAdvanceDetails.EmpAdvanceRecoveryID, EmpAdvanceDetails.OrderID Asc;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objEmployeeSpecificAdvanceStatemetns = JsonConvert.DeserializeObject<List<EmployeeSpecificAdvanceStatemetns>>(DataTableToJSon);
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

            if (objEmployeeSpecificAdvanceStatemetns.Count > 0)
                return objEmployeeSpecificAdvanceStatemetns;
            else
                return new List<EmployeeSpecificAdvanceStatemetns>();
        }

        /// <summary>
        /// Returns issued advance ledger rows grouped by Advance Type for one client.
        /// Only requests with transaction records are counted as assigned/issued.
        /// </summary>
        public DataTable GetAdvanceConfigurationDashboard(int clientId)
        {
            DataTable source = new DataTable();
            DataTable result = new DataTable();
            result.Columns.Add("AdvanceTypeID", typeof(int));
            result.Columns.Add("EmployeeCount", typeof(int));
            result.Columns.Add("IssuedAmount", typeof(decimal));
            result.Columns.Add("RepaymentReceivedAmount", typeof(decimal));
            result.Columns.Add("OutstandingBalance", typeof(decimal));

            if (clientId <= 0)
                return result;

            OleDbConnection connection = null;
            try
            {
                connection = dbStaffSync.openDBConnection();
                const string query =
                    "SELECT " +
                        "E.EmpID, " +
                        "R.EmpAdvanceRequestID, " +
                        "R.AdvanceTypeID, " +
                        "D.EmpAdvanceRecoveryID, " +
                        "D.CrBalance, " +
                        "D.DrBalance, " +
                        "D.CBalance " +
                    "FROM " +
                        "((EmpMas AS E INNER JOIN PersonalInfoMas AS P ON E.EmpID = P.EmpID) " +
                        "INNER JOIN EmpAdvanceRequestMas AS R ON P.PersonalInfoID = R.PersonalInfoID) " +
                        "INNER JOIN EmpAdvanceDetails AS D ON R.EmpAdvanceRequestID = D.EmpAdvanceRequestID " +
                    "WHERE " +
                        "E.ClientID = ? " +
                        "AND R.IsActive = True " +
                        "AND R.IsDeleted = False " +
                    "ORDER BY R.AdvanceTypeID, R.EmpAdvanceRequestID, D.EmpAdvanceRecoveryID";

                using (OleDbCommand command = connection.CreateCommand())
                {
                    command.CommandType = CommandType.Text;
                    command.CommandText = query;
                    command.Parameters.Add("?", OleDbType.Integer).Value = clientId;
                    using (OleDbDataAdapter adapter = new OleDbDataAdapter(command))
                        adapter.Fill(source);
                }

                var requestTotals = source.Rows.Cast<DataRow>()
                    .GroupBy(r => new
                    {
                        AdvanceTypeID = Convert.ToInt32(r["AdvanceTypeID"]),
                        EmpID = Convert.ToInt32(r["EmpID"]),
                        RequestID = Convert.ToInt32(r["EmpAdvanceRequestID"])
                    })
                    .Select(g =>
                    {
                        var latest = g.OrderByDescending(r => Convert.ToInt32(r["EmpAdvanceRecoveryID"])).First();
                        return new
                        {
                            g.Key.AdvanceTypeID,
                            g.Key.EmpID,
                            Issued = g.Sum(r => r["CrBalance"] == DBNull.Value ? 0m : Convert.ToDecimal(r["CrBalance"])),
                            Repaid = g.Sum(r => r["DrBalance"] == DBNull.Value ? 0m : Convert.ToDecimal(r["DrBalance"])),
                            Balance = latest["CBalance"] == DBNull.Value ? 0m : Convert.ToDecimal(latest["CBalance"])
                        };
                    });

                foreach (var typeGroup in requestTotals.GroupBy(x => x.AdvanceTypeID))
                {
                    DataRow row = result.NewRow();
                    row["AdvanceTypeID"] = typeGroup.Key;
                    row["EmployeeCount"] = typeGroup.Select(x => x.EmpID).Distinct().Count();
                    row["IssuedAmount"] = typeGroup.Sum(x => x.Issued);
                    row["RepaymentReceivedAmount"] = typeGroup.Sum(x => x.Repaid);
                    row["OutstandingBalance"] = typeGroup.Sum(x => x.Balance);
                    result.Rows.Add(row);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "GetAdvanceConfigurationDashboard failed for client {0}: {1}", clientId, ex);
                throw;
            }
            finally
            {
                if (connection != null)
                    dbStaffSync.closeDBConnection();
            }

            return result;
        }
    }
}
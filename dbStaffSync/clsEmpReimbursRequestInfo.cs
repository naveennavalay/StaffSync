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
    public class clsEmpReimbursRequestInfo
    {
        dbStaffSync dbStaffSync = new dbStaffSync();
        OleDbConnection conn = null;
        DataSet dtDataset = null;
        clsGenFunc objGenFunc = new clsGenFunc();

        public clsEmpReimbursRequestInfo() { 

        }

        public List<ReimbursementPaymentsPendingList> getEmpSpecificReimbursmentPaymentInfo(int txtEmpID)
        {
            List<ReimbursementPaymentsPendingList> objReimbursementPaymentsPendingList = new List<ReimbursementPaymentsPendingList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "";

                strQuery = @"SELECT
                                EmpMas.EmpCode,
                                EmpMas.EmpName,
                                DesigMas.DesignationTitle,
                                DepMas.DepartmentTitle,
                                ReimbursementHeaderMas.ReimbID,
                                ReimbursementHeaderMas.ReimbTitle,
                                ReimbRequestMas.ReimbRequestDescription,
                                ReimbRequestMas.ReimbRequestID,
                                ReimbRequestMas.ReimbRequestCode,
                                ReimbRequestMas.ReimbRequestDate,
                                ReimbRequestMas.ReimbRequestStatus,
                                LatestDetail.ReimbRequestDetailID,
                                LatestDetail.ReimbRequestTRDate,
                                LatestDetail.CBalance,
                                LatestDetail.Comments,
                                EmpMas.IsActive AS EmpIsActive,
                                EmpMas.IsDeleted AS EmpIsDeleted,
                                ReimbRequestMas.IsActive AS RequestIsActive,
                                ReimbRequestMas.IsDeleted AS RequestIsDeleted,
                                EmpMas.EmpID,
                                ClientMas.ClientID,
                                ReimbursRequestInfo.IncludeInNextPayslipProcess
                            FROM
                                (
                                    ReimbursementHeaderMas
                                    INNER JOIN (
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
                                        INNER JOIN ReimbursRequestInfo ON PersonalInfoMas.PersonalInfoID = ReimbursRequestInfo.PersonalInfoID
                                    ) ON ReimbursementHeaderMas.ReimbID = ReimbursRequestInfo.ReimbID
                                )
                                INNER JOIN (
                                    ReimbRequestMas
                                    INNER JOIN ReimbRequestDetailInfo AS LatestDetail ON ReimbRequestMas.ReimbRequestID = LatestDetail.ReimbRequestID
                                ) ON ReimbursRequestInfo.ReimbursRequestID = ReimbRequestMas.ReimbursRequestID
                            WHERE
                                (
                                    (
                                        (LatestDetail.ReimbRequestDetailID) = (
                                            SELECT
                                                MAX(D.ReimbRequestDetailID)
                                            FROM
                                                ReimbRequestDetailInfo AS D
                                            WHERE
                                                D.ReimbRequestID = ReimbRequestMas.ReimbRequestID
                                        )
                                    )
                                    AND ((LatestDetail.CBalance) > 0)
                                    AND ((EmpMas.IsActive) = True)
                                    AND ((EmpMas.IsDeleted) = False)
                                    AND ((ReimbRequestMas.IsActive) = True)
                                    AND ((ReimbRequestMas.IsDeleted) = False)
                                    AND ((EmpMas.EmpID) = " + txtEmpID + @")
                                    AND ((EmpMas.ResignedStatus) = False)
                                    AND ((PersonalInfoMas.ProfileCategoryMasID) = False)
                                    AND ((ReimbursRequestInfo.IncludeInNextPayslipProcess) = False))
                            ORDER BY
                                ReimbursementHeaderMas.ReimbID,
                                ReimbRequestMas.ReimbRequestID,
                                ReimbRequestMas.ReimbRequestDate,
                                LatestDetail.ReimbRequestDetailID,
                                LatestDetail.ReimbRequestTRDate;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objReimbursementPaymentsPendingList = JsonConvert.DeserializeObject<List<ReimbursementPaymentsPendingList>>(DataTableToJSon);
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

            return objReimbursementPaymentsPendingList;
        }

        public List<ReimbursementPaymentsPendingList> getSelectedReimbursmentPaymentPendingList(int txtRequestID)
        {
            List<ReimbursementPaymentsPendingList> objReimbursementPaymentsPendingList = new List<ReimbursementPaymentsPendingList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "";

                strQuery = @"SELECT
                                EmpMas.EmpCode,
                                EmpMas.EmpName,
                                DesigMas.DesignationTitle,
                                DepMas.DepartmentTitle,
                                ReimbursementHeaderMas.ReimbID,
                                ReimbursementHeaderMas.ReimbTitle,
                                ReimbRequestMas.ReimbRequestDescription,
                                ReimbRequestMas.ReimbRequestID,
                                ReimbRequestMas.ReimbRequestCode,
                                ReimbRequestMas.ReimbRequestDate,
                                ReimbRequestMas.ReimbRequestStatus,
                                LatestDetail.ReimbRequestDetailID,
                                LatestDetail.ReimbRequestTRDate,
                                LatestDetail.CBalance,
                                LatestDetail.Comments,
                                EmpMas.IsActive AS EmpIsActive,
                                EmpMas.IsDeleted AS EmpIsDeleted,
                                ReimbRequestMas.IsActive AS RequestIsActive,
                                ReimbRequestMas.IsDeleted AS RequestIsDeleted,
                                EmpMas.EmpID,
                                ClientMas.ClientID,
                                ReimbursRequestInfo.IncludeInNextPayslipProcess
                            FROM
                                (
                                    ReimbursementHeaderMas
                                    INNER JOIN (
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
                                        INNER JOIN ReimbursRequestInfo ON PersonalInfoMas.PersonalInfoID = ReimbursRequestInfo.PersonalInfoID
                                    ) ON ReimbursementHeaderMas.ReimbID = ReimbursRequestInfo.ReimbID
                                )
                                INNER JOIN (
                                    ReimbRequestMas
                                    INNER JOIN ReimbRequestDetailInfo AS LatestDetail ON ReimbRequestMas.ReimbRequestID = LatestDetail.ReimbRequestID
                                ) ON ReimbursRequestInfo.ReimbursRequestID = ReimbRequestMas.ReimbursRequestID
                            WHERE
                                (
                                    ((ReimbRequestMas.ReimbRequestID) = " + txtRequestID + @")
                                    AND ((ReimbRequestMas.ReimbRequestStatus) = ""In Progress"")
                                    AND ((LatestDetail.ReimbRequestDetailID) = (SELECT MAX(D.ReimbRequestDetailID) FROM ReimbRequestDetailInfo AS D WHERE
                                                D.ReimbRequestID = ReimbRequestMas.ReimbRequestID))
                                    AND ((EmpMas.IsActive) = True)
                                    AND ((EmpMas.IsDeleted) = False)
                                    AND ((ReimbRequestMas.IsActive) = True)
                                    AND ((ReimbRequestMas.IsDeleted) = False)
                                    AND ((EmpMas.EmpID) > 1)
                                    AND ((ReimbursRequestInfo.IncludeInNextPayslipProcess) = False))
                            ORDER BY
                                ReimbursementHeaderMas.ReimbID,
                                ReimbRequestMas.ReimbRequestID,
                                ReimbRequestMas.ReimbRequestDate,
                                LatestDetail.ReimbRequestDetailID,
                                LatestDetail.ReimbRequestTRDate;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objReimbursementPaymentsPendingList = JsonConvert.DeserializeObject<List<ReimbursementPaymentsPendingList>>(DataTableToJSon);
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

            return objReimbursementPaymentsPendingList;
        }

        public List<ReimbursementPaymentsPendingList> GetReimbursmentPaymentPendingList(int txtClientID)
        {
            List<ReimbursementPaymentsPendingList> objReimbursementPaymentsPendingList = new List<ReimbursementPaymentsPendingList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "";

                strQuery = @"SELECT
                                EmpMas.EmpCode,
                                EmpMas.EmpName,
                                DesigMas.DesignationTitle,
                                DepMas.DepartmentTitle,
                                ReimbursementHeaderMas.ReimbID,
                                ReimbursementHeaderMas.ReimbTitle,
                                ReimbRequestMas.ReimbRequestDescription,
                                ReimbRequestMas.ReimbRequestID,
                                ReimbRequestMas.ReimbRequestCode,
                                ReimbRequestMas.ReimbRequestDate,
                                ReimbRequestMas.ReimbRequestStatus,
                                LatestDetail.ReimbRequestDetailID,
                                LatestDetail.ReimbRequestTRDate,
                                LatestDetail.CBalance,
                                LatestDetail.Comments,
                                EmpMas.IsActive AS EmpIsActive,
                                EmpMas.IsDeleted AS EmpIsDeleted,
                                ReimbRequestMas.IsActive AS RequestIsActive,
                                ReimbRequestMas.IsDeleted AS RequestIsDeleted,
                                EmpMas.EmpID,
                                ClientMas.ClientID,
                                ReimbursRequestInfo.IncludeInNextPayslipProcess
                            FROM
                                (
                                    ReimbursementHeaderMas
                                    INNER JOIN (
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
                                        INNER JOIN ReimbursRequestInfo ON PersonalInfoMas.PersonalInfoID = ReimbursRequestInfo.PersonalInfoID
                                    ) ON ReimbursementHeaderMas.ReimbID = ReimbursRequestInfo.ReimbID
                                )
                                INNER JOIN (
                                    ReimbRequestMas
                                    INNER JOIN ReimbRequestDetailInfo AS LatestDetail ON ReimbRequestMas.ReimbRequestID = LatestDetail.ReimbRequestID
                                ) ON ReimbursRequestInfo.ReimbursRequestID = ReimbRequestMas.ReimbursRequestID
                            WHERE
                                (
                                    (
                                        (ReimbRequestMas.ReimbRequestStatus) = ""In Progress""
                                    )
                                    AND (
                                        (LatestDetail.ReimbRequestDetailID) = (
                                            SELECT
                                                MAX(D.ReimbRequestDetailID)
                                            FROM
                                                ReimbRequestDetailInfo AS D
                                            WHERE
                                                D.ReimbRequestID = ReimbRequestMas.ReimbRequestID
                                        )
                                    )
                                    AND ((EmpMas.IsActive) = True)
                                    AND ((EmpMas.IsDeleted) = False)
                                    AND ((ReimbRequestMas.IsActive) = True)
                                    AND ((ReimbRequestMas.IsDeleted) = False)
                                    AND ((EmpMas.ResignedStatus) = False)
                                    AND ((PersonalInfoMas.GoldProfile) = False)
                                    AND ((EmpMas.EmpID) > 1)
                                    AND ((ClientMas.ClientID) = " + txtClientID + @")
                                    AND ((ReimbursRequestInfo.IncludeInNextPayslipProcess) = False))
                            ORDER BY
                                ReimbursementHeaderMas.ReimbID,
                                ReimbRequestMas.ReimbRequestID,
                                ReimbRequestMas.ReimbRequestDate,
                                LatestDetail.ReimbRequestDetailID,
                                LatestDetail.ReimbRequestTRDate;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objReimbursementPaymentsPendingList = JsonConvert.DeserializeObject<List<ReimbursementPaymentsPendingList>>(DataTableToJSon);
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

            return objReimbursementPaymentsPendingList;
        }

        public List<ReimbursementInfoPendingList> FirstApprovalPendingReimbursmentApprovalList(int txtClientID, int txtApproverID)
        {
            List<ReimbursementInfoPendingList> objReimbursementInfoPendingListInfo = new List<ReimbursementInfoPendingList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "";

                strQuery = @"SELECT
                                EmpMas.EmpID,
                                EmpMas.EmpCode,
                                EmpMas.EmpName,
                                DesigMas.DesignationTitle,
                                DepMas.DepartmentTitle,
                                ReimbursRequestInfo.ReimbursRequestID,
                                ReimbursRequestInfo.ReimbursRequestCode,
                                ReimbursementHeaderMas.ReimbID,
                                ReimbursementHeaderMas.ReimbTitle,
                                ReimbursRequestInfo.ReimbursAproveBy1,
                                ReimbursRequestInfo.ReimbursRequestDate,
                                ReimbursRequestInfo.ReimbursRequestAmount,
                                ReimbursRequestInfo.ReimbursAproveComments1,
                                ReimbursRequestInfo.ReimbursAproveStatus1,
                                ReimbursRequestInfo.ReimbursRequestFinalStatus,
                                ReimbursRequestInfo.ReimbursAproveStatus2,
                                ReimbursRequestInfo.ReimbursAproveBy2,
                                IIf(ReimbursRequestInfo.ReimbursAproveStatus1 = False, ""Pending"", """") AS RequestStatus,
                                ReimbursRequestInfo.IsActive,
                                ReimbursRequestInfo.IsDeleted,
                                ClientMas.ClientID
                            FROM
                                ReimbursementHeaderMas
                                INNER JOIN (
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
                                    INNER JOIN ReimbursRequestInfo ON PersonalInfoMas.PersonalInfoID = ReimbursRequestInfo.PersonalInfoID
                                ) ON ReimbursementHeaderMas.ReimbID = ReimbursRequestInfo.ReimbID
                            WHERE
                                (
                                    ((EmpMas.EmpID) > 1)
                                    AND ((ReimbursRequestInfo.ReimbursAproveBy1) = " + txtApproverID + @")
                                    AND ((ReimbursRequestInfo.ReimbursAproveStatus1) = False)
                                    AND ((ReimbursRequestInfo.ReimbursRequestFinalStatus) = False)
                                    AND ((ReimbursRequestInfo.ReimbursAproveStatus2) = False)
                                    AND ((ReimbursRequestInfo.IsActive) = True)
                                    AND ((ReimbursRequestInfo.IsDeleted) = False)
                                    AND ((ClientMas.ClientID) = " + txtClientID + @")
                                )
                            ORDER BY
                                EmpMas.EmpID,
                                ReimbursRequestInfo.ReimbursRequestID,
                                ReimbursRequestInfo.ReimbursRequestDate;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objReimbursementInfoPendingListInfo = JsonConvert.DeserializeObject<List<ReimbursementInfoPendingList>>(DataTableToJSon);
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

            return objReimbursementInfoPendingListInfo;
        }

        public List<ReimbursementInfoPendingList> SecondApprovalPendingReimbursmentApprovalList(int txtClientID, int txtApproverID)
        {
            List<ReimbursementInfoPendingList> objReimbursementInfoPendingListInfo = new List<ReimbursementInfoPendingList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "";

                strQuery = @"SELECT
                                EmpMas.EmpID,
                                EmpMas.EmpCode,
                                EmpMas.EmpName,
                                DesigMas.DesignationTitle,
                                DepMas.DepartmentTitle,
                                ReimbursRequestInfo.ReimbursRequestID,
                                ReimbursRequestInfo.ReimbursRequestCode,
                                ReimbursementHeaderMas.ReimbID,
                                ReimbursementHeaderMas.ReimbTitle,
                                ReimbursRequestInfo.ReimbursAproveBy2,
                                ReimbursRequestInfo.ReimbursRequestDate,
                                ReimbursRequestInfo.ReimbursRequestAmount,
                                ReimbursRequestInfo.ReimbursAproveComments1,
                                ReimbursRequestInfo.ReimbursAproveStatus1,
                                ReimbursRequestInfo.ReimbursRequestFinalStatus,
                                ReimbursRequestInfo.ReimbursAproveStatus2,
                                IIf(ReimbursRequestInfo.ReimbursAproveStatus2 = False, ""Pending"", """") AS RequestStatus,
                                ReimbursRequestInfo.IsActive,
                                ReimbursRequestInfo.IsDeleted,
                                ClientMas.ClientID
                            FROM
                                ReimbursementHeaderMas
                                INNER JOIN (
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
                                    INNER JOIN ReimbursRequestInfo ON PersonalInfoMas.PersonalInfoID = ReimbursRequestInfo.PersonalInfoID
                                ) ON ReimbursementHeaderMas.ReimbID = ReimbursRequestInfo.ReimbID
                            WHERE
                                (
                                    ((EmpMas.EmpID) > 1)
                                    AND ((ReimbursRequestInfo.ReimbursAproveBy2) = " + txtApproverID + @")
                                    AND (
                                        (ReimbursRequestInfo.ReimbursAproveStatus1) = True
                                    )
                                    AND (
                                        (ReimbursRequestInfo.ReimbursRequestFinalStatus) = False
                                    )
                                    AND (
                                        (ReimbursRequestInfo.ReimbursAproveStatus2) = False
                                    )
                                    AND ((ReimbursRequestInfo.IsActive) = True)
                                    AND ((ReimbursRequestInfo.IsDeleted) = False)
                                    AND ((ClientMas.ClientID) = " + txtClientID + @")
                                )
                            ORDER BY
                                EmpMas.EmpID,
                                ReimbursRequestInfo.ReimbursRequestID,
                                ReimbursRequestInfo.ReimbursRequestDate;";
                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objReimbursementInfoPendingListInfo = JsonConvert.DeserializeObject<List<ReimbursementInfoPendingList>>(DataTableToJSon);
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

            return objReimbursementInfoPendingListInfo;
        }

        public List<ReimbursementTransactionList> getReimbursmentTransactionList(int txtReimbRequestID)
        {
            List<ReimbursementTransactionList> objReimbursementTransactionListInfo = new List<ReimbursementTransactionList>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "";

                strQuery = @"SELECT
                                    ReimbRequestDetailInfo.ReimbRequestDetailID,
                                    ReimbRequestDetailInfo.ReimbRequestID,
                                    ReimbRequestDetailInfo.ReimbRequestTRDate,
                                    ReimbRequestDetailInfo.OBalance,
                                    ReimbRequestDetailInfo.CrAmount,
                                    ReimbRequestDetailInfo.DrAmount,
                                    ReimbRequestDetailInfo.CBalance,
                                    ReimbRequestDetailInfo.TRType,
                                    ReimbRequestDetailInfo.Comments,
                                    ReimbRequestDetailInfo.OrderID
                                FROM
                                    ReimbRequestDetailInfo
                                WHERE
                                    (((ReimbRequestDetailInfo.ReimbRequestID) = " + txtReimbRequestID + @"))
                                ORDER BY
                                    ReimbRequestDetailInfo.ReimbRequestDetailID,
                                    ReimbRequestDetailInfo.ReimbRequestTRDate,
                                    ReimbRequestDetailInfo.OrderID;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objReimbursementTransactionListInfo = JsonConvert.DeserializeObject<List<ReimbursementTransactionList>>(DataTableToJSon);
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

            return objReimbursementTransactionListInfo;
        }

        // ADD THIS METHOD INSIDE the existing dbStaffSync.clsEmpReimbursRequestInfo class.
        // This is additive: retain every existing method unchanged.
        // Returns the employee's own reimbursement request rows (not the approver's queue).
        /// <summary>
        /// Returns all active reimbursement requests raised by the employee that
        /// are still awaiting approval. Approver employee details are resolved
        /// through separate LEFT JOINs so a missing approver record never hides a request.
        /// </summary>
        public DataTable GetEmployeeReimbursementDashboardRequests(int employeeId)
        {
            if (employeeId <= 0)
                throw new ArgumentException("A valid employee ID is required.", "employeeId");

            DataTable result = new DataTable("EmployeeReimbursementRequests");
            try
            {
                conn = dbStaffSync.openDBConnection();
                string sql = @"SELECT
                                    E.EmpID,
                                    RI.ReimbursRequestID,
                                    RI.ReimbursRequestCode AS RequestCode,
                                    RI.ReimbursRequestDate AS RequestDate,
                                    RH.ReimbTitle AS ReimbursementTitle,
                                    RI.ReimbursRequestAmount AS RequestAmount,
                                    RI.ReimbursAproveBy1,
                                    A1.EmpCode AS FirstApproverEmpCode,
                                    A1.EmpName AS FirstApproverEmpName,
                                    RI.ReimbursAproveStatus1 AS FirstApprovalComplete,
                                    RI.ReimbursAproveComments1 AS FirstApprovalComments,
                                    RI.ReimbursAproveBy2,
                                    A2.EmpCode AS SecondApproverEmpCode,
                                    A2.EmpName AS SecondApproverEmpName,
                                    RI.ReimbursAproveStatus2 AS SecondApprovalComplete,
                                    RI.ReimbursAproveComments2 AS SecondApprovalComments,
                                    RI.ReimbursRequestFinalStatus AS FinalApprovalComplete,
                                    RI.IsActive AS RequestIsActive,
                                    RI.IsDeleted AS RequestIsDeleted,
                                    IIf(RI.ReimbursAproveStatus1 = False,
                                        'Pending with First Approver',
                                        IIf(RI.ReimbursAproveStatus2 = False,
                                            'Pending with Second Approver',
                                            'Approval Completed')) AS ApprovalStage
                                FROM
                                    (((
                                        (EmpMas AS E
                                            INNER JOIN PersonalInfoMas AS P
                                                ON E.EmpID = P.EmpID)
                                        INNER JOIN ReimbursRequestInfo AS RI
                                            ON P.PersonalInfoID = RI.PersonalInfoID)
                                        INNER JOIN ReimbursementHeaderMas AS RH
                                            ON RI.ReimbID = RH.ReimbID)
                                        LEFT JOIN EmpMas AS A1
                                            ON RI.ReimbursAproveBy1 = A1.EmpID)
                                    LEFT JOIN EmpMas AS A2
                                        ON RI.ReimbursAproveBy2 = A2.EmpID
                                WHERE
                                    E.EmpID = ?
                                    AND RI.ReimbursAproveStatus1 = False
                                    AND RI.ReimbursAproveStatus2 = False
                                    AND RI.ReimbursRequestFinalStatus = False
                                    AND RI.IsActive = True
                                    AND RI.IsDeleted = False
                                ORDER BY
                                    RI.ReimbursRequestID DESC,
                                    RI.ReimbursRequestDate DESC;";

                using (OleDbCommand command = conn.CreateCommand())
                {
                    command.CommandType = CommandType.Text;
                    command.CommandText = sql;
                    // OleDb parameters are positional. Keep this order aligned with '?'.
                    command.Parameters.Add("?", OleDbType.Integer).Value = employeeId;
                    using (OleDbDataAdapter adapter = new OleDbDataAdapter(command))
                        adapter.Fill(result);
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
        /// Returns every ledger transaction belonging to the signed-in employee's
        /// fully approved reimbursement requests. One result row represents one
        /// ReimbRequestDetailInfo transaction; no latest-row filtering is applied.
        /// </summary>
        public DataTable GetEmployeeApprovedReimbursementTransactions(int employeeId)
        {
            if (employeeId <= 0)
                throw new ArgumentException("A valid employee ID is required.", "employeeId");

            DataTable result = new DataTable("EmployeeApprovedReimbursementTransactions");
            try
            {
                conn = dbStaffSync.openDBConnection();
                string sql = @"
                    SELECT
                        E.EmpID,
                        E.EmpCode,
                        E.EmpName,
                        RI.ReimbursRequestID,
                        RI.ReimbursRequestCode AS ApprovalRequestCode,
                        RI.ReimbursRequestDate AS ApprovalRequestDate,
                        RI.ReimbursRequestAmount AS ApprovedRequestAmount,
                        RH.ReimbID,
                        RH.ReimbTitle AS ReimbursementTitle,
                        RM.ReimbRequestID,
                        RM.ReimbRequestCode AS TransactionRequestCode,
                        RM.ReimbRequestDate AS TransactionRequestDate,
                        RM.ReimbRequestDescription AS Description,
                        RM.ReimbRequestStatus AS TransactionRequestStatus,
                        RD.ReimbRequestDetailID,
                        RD.ReimbRequestTRDate AS TransactionDate,
                        RD.OBalance,
                        RD.CrAmount,
                        RD.DrAmount,
                        RD.CBalance,
                        RD.TRType,
                        RD.Comments,
                        RD.OrderID
                    FROM
                        (((((EmpMas AS E
                        INNER JOIN PersonalInfoMas AS P ON E.EmpID = P.EmpID)
                        INNER JOIN ReimbursRequestInfo AS RI ON P.PersonalInfoID = RI.PersonalInfoID)
                        INNER JOIN ReimbursementHeaderMas AS RH ON RI.ReimbID = RH.ReimbID)
                        INNER JOIN ReimbRequestMas AS RM ON RI.ReimbursRequestID = RM.ReimbursRequestID)
                        INNER JOIN ReimbRequestDetailInfo AS RD ON RM.ReimbRequestID = RD.ReimbRequestID)
                    WHERE
                        E.EmpID = ?
                        AND RI.ReimbursAproveStatus1 = True
                        AND RI.ReimbursAproveStatus2 = True
                        AND RI.ReimbursRequestFinalStatus = True
                        AND RI.IsActive = True
                        AND RI.IsDeleted = False
                        AND RM.IsActive = True
                        AND RM.IsDeleted = False
                    ORDER BY
                        RM.ReimbRequestID,
                        RD.ReimbRequestDetailID,
                        RD.OrderID,
                        RD.ReimbRequestTRDate;";

                using (OleDbCommand command = conn.CreateCommand())
                {
                    command.CommandType = CommandType.Text;
                    command.CommandText = sql;
                    command.Parameters.Add("?", OleDbType.Integer).Value = employeeId;
                    using (OleDbDataAdapter adapter = new OleDbDataAdapter(command))
                        adapter.Fill(result);
                }
                return result;
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
        }

        public int UpdateReimbursmentRequestFirstApprover(int ReimbursRequestID, string FirstApproverStatus)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "";

                if (FirstApproverStatus == "Approved")
                {
                    strQuery = "UPDATE ReimbursRequestInfo SET ReimbursAproveDate1 = #" + Convert.ToDateTime(DateTime.Today).ToString("dd-MMM-yyyy") + "#, ReimbursAproveStatus1 = True, ReimbursAproveStatus2 = False, ReimbursRequestFinalStatus = False WHERE ReimbursRequestID = " + ReimbursRequestID;
                }
                else if (FirstApproverStatus == "In Progress")
                {
                    strQuery = "UPDATE ReimbursRequestInfo SET ReimbursAproveDate1 = #" + Convert.ToDateTime(DateTime.Today).ToString("dd-MMM-yyyy") + "#, ReimbursAproveStatus1 = False, ReimbursAproveStatus2 = False, ReimbursRequestFinalStatus = False WHERE ReimbursRequestID = " + ReimbursRequestID;
                }
                else if (FirstApproverStatus == "Cancelled")
                {
                    strQuery = "UPDATE ReimbursRequestInfo SET ReimbursAproveDate1 = #" + Convert.ToDateTime(DateTime.Today).ToString("dd-MMM-yyyy") + "#, IsActive = False, IsDeleted = True, ReimbursAproveStatus1 = True, ReimbursAproveStatus2 = False, ReimbursRequestFinalStatus = False WHERE ReimbursRequestID = " + ReimbursRequestID;
                }
                else if (FirstApproverStatus == "Rejected")
                {
                    strQuery = "UPDATE ReimbursRequestInfo SET ReimbursAproveDate1 = #" + Convert.ToDateTime(DateTime.Today).ToString("dd-MMM-yyyy") + "#, IsActive = False, IsDeleted = True, ReimbursAproveStatus1 = False, ReimbursAproveStatus2 = False, ReimbursRequestFinalStatus = False WHERE ReimbursRequestID = " + ReimbursRequestID;
                }

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = ReimbursRequestID;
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

        public int UpdateReimbursmentRequestSecondApprover(int ReimbursRequestID, string SecondApproverStatus)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "";

                if (SecondApproverStatus == "Approved")
                {
                    strQuery = "UPDATE ReimbursRequestInfo SET ReimbursApproveDate2 = #" + Convert.ToDateTime(DateTime.Today).ToString("dd-MMM-yyyy") + "#, ReimbursAproveStatus2 = True, ReimbursRequestFinalStatus = True WHERE ReimbursRequestID = " + ReimbursRequestID;
                }
                else if (SecondApproverStatus == "In Progress")
                {
                    strQuery = "UPDATE ReimbursRequestInfo SET ReimbursApproveDate2 = #" + Convert.ToDateTime(DateTime.Today).ToString("dd-MMM-yyyy") + "#, ReimbursAproveStatus2 = False, ReimbursAproveStatus2 = False, ReimbursRequestFinalStatus = False WHERE ReimbursRequestID = " + ReimbursRequestID;
                }
                else if (SecondApproverStatus == "Cancelled")
                {
                    strQuery = "UPDATE ReimbursRequestInfo SET ReimbursApproveDate2 = #" + Convert.ToDateTime(DateTime.Today).ToString("dd-MMM-yyyy") + "#, IsActive = False, IsDeleted = True, ReimbursAproveStatus2 = True, ReimbursAproveStatus2 = False, ReimbursRequestFinalStatus = False WHERE ReimbursRequestID = " + ReimbursRequestID;
                }
                else if (SecondApproverStatus == "Rejected")
                {
                    strQuery = "UPDATE ReimbursRequestInfo SET ReimbursApproveDate2 = #" + Convert.ToDateTime(DateTime.Today).ToString("dd-MMM-yyyy") + "#, IsActive = False, IsDeleted = True, ReimbursAproveStatus2 = False, ReimbursRequestFinalStatus = False WHERE ReimbursRequestID = " + ReimbursRequestID;
                }

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = ReimbursRequestID;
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

        public int InsertEmployeeReimbursmentRequestInfo(int PersonalInfoID, bool IsActive, bool IsDeleted, int ReimbID, DateTime? ReimbursRequestDate, decimal ReimbursRequestAmount, 
            bool ReimbursAproveStatus1, DateTime? ReimbursAproveDate1, int ReimbursAproveBy1, string ReimbursAproveComments1, bool ReimbursAproveStatus2, DateTime? ReimbursApproveDate2, int ReimbursAproveBy2, string ReimbursAproveComments2, bool ReimbursRequestFinalStatus, bool IncludeInNextPayslipProcess)
        {
            int affectedRows = 0;
            try
            {
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("ReimbursRequestInfo", "ReimbursRequestID");

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO ReimbursRequestInfo (ReimbursRequestID, ReimbursRequestCode, PersonalInfoID, IsActive, IsDeleted, ReimbID, ReimbursRequestDate, ReimbursRequestAmount, ReimbursAproveStatus1, ReimbursAproveDate1, ReimbursAproveBy1, ReimbursAproveComments1, ReimbursAproveStatus2, ReimbursApproveDate2, ReimbursAproveBy2, ReimbursAproveComments2, ReimbursRequestFinalStatus, IncludeInNextPayslipProcess) VALUES " +
                 "(" + maxRowCount.Data + ",'" + "RMB-REQ-" + (maxRowCount.Data).ToString().PadLeft(4, '0').Trim() + "'," + PersonalInfoID + "," + IsActive + "," + IsDeleted + "," + ReimbID + ",#" + Convert.ToDateTime(ReimbursRequestDate).ToString("dd-MMM-yyyy") + "#," + ReimbursRequestAmount + "," + ReimbursAproveStatus1 + ",#" + Convert.ToDateTime(ReimbursAproveDate1).ToString("dd-MMM-yyyy") + "#," + ReimbursAproveBy1 + ",'" + ReimbursAproveComments1 + "'," + ReimbursAproveStatus2 + ",#" + Convert.ToDateTime(ReimbursApproveDate2).ToString("dd-MMM-yyyy") + "#," + ReimbursAproveBy2 + ",'" + ReimbursAproveComments2 + "'," + ReimbursRequestFinalStatus + "," + IncludeInNextPayslipProcess + ")";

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

        public int InsertEmployeeReimbursmentRequestMasInfo(DateTime ReimbRequestDate, string ReimbRequestDescription, string ReimbRequestStatus, bool IsActive, bool IsDeleted, int ReimbursRequestID)
        {
            int affectedRows = 0;
            try
            {
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("ReimbRequestMas", "ReimbRequestID");

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO ReimbRequestMas (ReimbRequestID, ReimbRequestCode, ReimbRequestDate, ReimbRequestDescription, ReimbRequestStatus, IsActive, IsDeleted, OrderID, ReimbursRequestID) VALUES " +
                 "(" + maxRowCount.Data + ",'" + "RMB-REQ-" + (maxRowCount.Data).ToString().PadLeft(4, '0').Trim() + "',#" + Convert.ToDateTime(ReimbRequestDate).ToString("dd-MMM-yyyy") + "#, '" + ReimbRequestDescription + "', '" + ReimbRequestStatus + "', " + IsActive + "," + IsDeleted + "," + maxRowCount.Data + ", " + ReimbursRequestID + ")";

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

        public int UpdateEmployeeReimbursmentRequestStatus(int ReimbRequestID, string ReimbStatus)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE ReimbRequestMas SET ReimbRequestStatus = '" + ReimbStatus + "' WHERE ReimbRequestID = " + ReimbRequestID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = ReimbRequestID;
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

        public int InsertEmployeeReimbursmentRequestDetailedInfo(int ReimbRequestID, DateTime ReimbRequestTRDate, decimal OBalance, decimal CrAmount, decimal DrAmount, decimal CBalance, string TRType, string Comments)
        {
            int affectedRows = 0;
            try
            {
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("ReimbRequestDetailInfo", "ReimbRequestDetailID");

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO ReimbRequestDetailInfo (ReimbRequestDetailID, ReimbRequestID, ReimbRequestTRDate, OBalance, CrAmount, DrAmount, CBalance, TRType, Comments, OrderID) VALUES " +
                 "(" + maxRowCount.Data + ", " + ReimbRequestID + ", #" + Convert.ToDateTime(ReimbRequestTRDate).ToString("dd-MMM-yyyy") + "#, " + OBalance + ", " + CrAmount + ", " + DrAmount + ", " + CBalance + ", '" + TRType + "', '" + Comments + "', " + maxRowCount.Data + ")";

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

        /// <summary>Returns active reimbursement master rows for the web request dropdown.</summary>
        public DataTable GetActiveReimbursementTypes()
        {
            DataTable result = new DataTable("ReimbursementTypes");
            try
            {
                conn = dbStaffSync.openDBConnection();
                using (OleDbCommand command = conn.CreateCommand())
                {
                    command.CommandType = CommandType.Text;
                    command.CommandText = "SELECT ReimbID, ReimbTitle FROM ReimbursementHeaderMas WHERE IsActive = True AND IsDeleted = False ORDER BY ReimbTitle";
                    using (OleDbDataAdapter adapter = new OleDbDataAdapter(command)) adapter.Fill(result);
                }
                return result;
            }
            finally { conn = dbStaffSync.closeDBConnection(); }
        }

        /// <summary>
        /// Creates the initial employee request using the same business values as the WinForms Save flow.
        /// Employee, PersonalInfoID and reporting manager are resolved from the authenticated employee ID.
        /// Only ReimbursRequestInfo is inserted at submission time, matching the desktop workflow.
        /// </summary>
        public int CreateEmployeeReimbursementRequest(int employeeId, int reimbId, DateTime requestDate, decimal amount, bool includeInNextPayslipProcess, string description)
        {
            if (employeeId <= 0) throw new ArgumentException("A valid employee identity is required.", "employeeId");
            if (reimbId <= 0) throw new ArgumentException("A valid reimbursement type is required.", "reimbId");
            if (amount <= 0m) throw new ArgumentException("The reimbursement amount must be greater than zero.", "amount");
            if (requestDate == DateTime.MinValue || requestDate.Date > DateTime.Today) throw new ArgumentException("The request date is invalid.", "requestDate");

            int personalInfoId = 0;
            int reportingManagerId = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                using (OleDbCommand lookup = conn.CreateCommand())
                {
                    lookup.CommandType = CommandType.Text;
                    lookup.CommandText = "SELECT TOP 1 P.PersonalInfoID, E.EmpRepManID FROM EmpMas AS E INNER JOIN PersonalInfoMas AS P ON E.EmpID = P.EmpID WHERE E.EmpID = ? AND E.IsActive = True AND E.IsDeleted = False ORDER BY P.PersonalInfoID";
                    lookup.Parameters.Add("?", OleDbType.Integer).Value = employeeId;
                    using (OleDbDataReader reader = lookup.ExecuteReader())
                    {
                        if (!reader.Read()) throw new ArgumentException("The employee profile is not active or no personal profile is available.");
                        personalInfoId = Convert.ToInt32(reader["PersonalInfoID"]);
                        reportingManagerId = reader["EmpRepManID"] == DBNull.Value ? employeeId : Convert.ToInt32(reader["EmpRepManID"]);
                    }
                }
                using (OleDbCommand typeLookup = conn.CreateCommand())
                {
                    typeLookup.CommandType = CommandType.Text;
                    typeLookup.CommandText = "SELECT COUNT(*) FROM ReimbursementHeaderMas WHERE ReimbID = ? AND IsActive = True AND IsDeleted = False";
                    typeLookup.Parameters.Add("?", OleDbType.Integer).Value = reimbId;
                    if (Convert.ToInt32(typeLookup.ExecuteScalar()) == 0) throw new ArgumentException("The selected reimbursement type is no longer active.");
                }

                // Follow the established StaffSync ID/code convention (getMaxRowCount returns the next ID).
                Response<int> nextId = objGenFunc.getMaxRowCount("ReimbursRequestInfo", "ReimbursRequestID");
                if (nextId == null || nextId.Data <= 0) throw new InvalidOperationException("Unable to allocate a reimbursement request ID.");
                int requestId = nextId.Data;
                using (OleDbCommand insert = conn.CreateCommand())
                {
                    insert.CommandType = CommandType.Text;
                    insert.CommandText = @"INSERT INTO ReimbursRequestInfo
                        (ReimbursRequestID, ReimbursRequestCode, PersonalInfoID, IsActive, IsDeleted, ReimbID,
                         ReimbursRequestDate, ReimbursRequestAmount, ReimbursAproveStatus1, ReimbursAproveDate1,
                         ReimbursAproveBy1, ReimbursAproveComments1, ReimbursAproveStatus2, ReimbursApproveDate2,
                         ReimbursAproveBy2, ReimbursAproveComments2, ReimbursRequestFinalStatus, IncludeInNextPayslipProcess)
                        VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)";
                    insert.Parameters.Add("?", OleDbType.Integer).Value = requestId;
                    insert.Parameters.Add("?", OleDbType.VarWChar, 30).Value = "RMB-REQ-" + requestId.ToString().PadLeft(4, '0');
                    insert.Parameters.Add("?", OleDbType.Integer).Value = personalInfoId;
                    insert.Parameters.Add("?", OleDbType.Boolean).Value = true;
                    insert.Parameters.Add("?", OleDbType.Boolean).Value = false;
                    insert.Parameters.Add("?", OleDbType.Integer).Value = reimbId;
                    insert.Parameters.Add("?", OleDbType.Date).Value = requestDate.Date;
                    insert.Parameters.Add("?", OleDbType.Currency).Value = amount;
                    insert.Parameters.Add("?", OleDbType.Boolean).Value = false;
                    insert.Parameters.Add("?", OleDbType.Date).Value = DBNull.Value;
                    insert.Parameters.Add("?", OleDbType.Integer).Value = reportingManagerId;
                    insert.Parameters.Add("?", OleDbType.LongVarWChar).Value = description ?? String.Empty;
                    insert.Parameters.Add("?", OleDbType.Boolean).Value = false;
                    insert.Parameters.Add("?", OleDbType.Date).Value = DBNull.Value;
                    insert.Parameters.Add("?", OleDbType.Integer).Value = reportingManagerId;
                    insert.Parameters.Add("?", OleDbType.LongVarWChar).Value = description ?? String.Empty;
                    insert.Parameters.Add("?", OleDbType.Boolean).Value = false;
                    insert.Parameters.Add("?", OleDbType.Boolean).Value = includeInNextPayslipProcess;
                    return insert.ExecuteNonQuery() > 0 ? requestId : 0;
                }
            }
            finally { conn = dbStaffSync.closeDBConnection(); }
        }

        /// <summary>
        /// Records a reimbursement payment against the latest outstanding ledger balance.
        /// The request/client/balance checks, debit insertion and status update run in one transaction.
        /// </summary>
        public int RecordReimbursementPayment(int clientId, int requestId, DateTime paymentDate, decimal paymentAmount, string comments)
        {
            if (clientId <= 0) throw new ArgumentException("A valid client is required.", "clientId");
            if (requestId <= 0) throw new ArgumentException("A valid reimbursement request is required.", "requestId");
            if (paymentAmount <= 0m) throw new ArgumentException("Payment amount must be greater than zero.", "paymentAmount");
            if (paymentDate.Date > DateTime.Today) throw new ArgumentException("Payment date cannot be in the future.", "paymentDate");

            conn = dbStaffSync.openDBConnection();
            OleDbTransaction transaction = null;
            try
            {
                transaction = conn.BeginTransaction();
                decimal openingBalance;
                using (OleDbCommand balanceCommand = conn.CreateCommand())
                {
                    balanceCommand.Transaction = transaction;
                    balanceCommand.CommandType = CommandType.Text;
                    balanceCommand.CommandText = @"SELECT TOP 1 D.CBalance
                        FROM (((ReimbRequestMas AS R
                        INNER JOIN ReimbRequestDetailInfo AS D ON R.ReimbRequestID = D.ReimbRequestID)
                        INNER JOIN ReimbursRequestInfo AS RI ON R.ReimbursRequestID = RI.ReimbursRequestID)
                        INNER JOIN PersonalInfoMas AS P ON RI.PersonalInfoID = P.PersonalInfoID)
                        INNER JOIN EmpMas AS E ON P.EmpID = E.EmpID
                        WHERE R.ReimbRequestID = ? AND E.ClientID = ?
                          AND R.ReimbRequestStatus = 'In Progress'
                          AND R.IsActive = True AND R.IsDeleted = False
                          AND RI.IncludeInNextPayslipProcess = False
                        ORDER BY D.ReimbRequestDetailID DESC";
                    balanceCommand.Parameters.Add("@requestId", OleDbType.Integer).Value = requestId;
                    balanceCommand.Parameters.Add("@clientId", OleDbType.Integer).Value = clientId;
                    object value = balanceCommand.ExecuteScalar();
                    if (value == null || value == DBNull.Value)
                        throw new ArgumentException("The reimbursement request is not available for payment or has no outstanding balance.");
                    openingBalance = Convert.ToDecimal(value);
                }

                if (openingBalance <= 0m) throw new ArgumentException("This reimbursement request has no outstanding balance.");
                if (paymentAmount > openingBalance) throw new ArgumentException("Payment amount cannot exceed the outstanding balance.");
                decimal closingBalance = openingBalance - paymentAmount;
                int detailId;
                using (OleDbCommand idCommand = conn.CreateCommand())
                {
                    idCommand.Transaction = transaction;
                    idCommand.CommandText = "SELECT IIF(MAX(ReimbRequestDetailID) IS NULL, 1, MAX(ReimbRequestDetailID) + 1) FROM ReimbRequestDetailInfo";
                    detailId = Convert.ToInt32(idCommand.ExecuteScalar());
                }
                using (OleDbCommand insertCommand = conn.CreateCommand())
                {
                    insertCommand.Transaction = transaction;
                    insertCommand.CommandType = CommandType.Text;
                    insertCommand.CommandText = @"INSERT INTO ReimbRequestDetailInfo
                        (ReimbRequestDetailID, ReimbRequestID, ReimbRequestTRDate, OBalance, CrAmount, DrAmount, CBalance, TRType, Comments, OrderID)
                        VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)";
                    insertCommand.Parameters.Add("@detailId", OleDbType.Integer).Value = detailId;
                    insertCommand.Parameters.Add("@requestId", OleDbType.Integer).Value = requestId;
                    insertCommand.Parameters.Add("@date", OleDbType.Date).Value = paymentDate.Date;
                    insertCommand.Parameters.Add("@opening", OleDbType.Currency).Value = openingBalance;
                    insertCommand.Parameters.Add("@credit", OleDbType.Currency).Value = 0m;
                    insertCommand.Parameters.Add("@debit", OleDbType.Currency).Value = paymentAmount;
                    insertCommand.Parameters.Add("@closing", OleDbType.Currency).Value = closingBalance;
                    insertCommand.Parameters.Add("@type", OleDbType.VarWChar, 2).Value = "Dr";
                    insertCommand.Parameters.Add("@comments", OleDbType.VarWChar, 255).Value = (object)(comments ?? "To Reimbursement");
                    insertCommand.Parameters.Add("@orderId", OleDbType.Integer).Value = detailId;
                    if (insertCommand.ExecuteNonQuery() != 1) throw new InvalidOperationException("The payment transaction could not be inserted.");
                }
                using (OleDbCommand statusCommand = conn.CreateCommand())
                {
                    statusCommand.Transaction = transaction;
                    statusCommand.CommandText = "UPDATE ReimbRequestMas SET ReimbRequestStatus = ? WHERE ReimbRequestID = ?";
                    statusCommand.Parameters.Add("@status", OleDbType.VarWChar, 30).Value = closingBalance == 0m ? "Completed" : "In Progress";
                    statusCommand.Parameters.Add("@requestId", OleDbType.Integer).Value = requestId;
                    if (statusCommand.ExecuteNonQuery() != 1) throw new InvalidOperationException("The reimbursement request status could not be updated.");
                }
                transaction.Commit();
                return detailId;
            }
            catch
            {
                if (transaction != null) { try { transaction.Rollback(); } catch { } }
                throw;
            }
            finally
            {
                if (transaction != null) transaction.Dispose();
                conn = dbStaffSync.closeDBConnection();
            }
        }

    }
}
using ModelStaffSync;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.OleDb;
using System.Linq;
using System.Text;

namespace dbStaffSync
{
    public class clsEmployeeMaster
    {
        dbStaffSync dbStaffSync = new dbStaffSync();
        OleDbConnection conn = null;
        DataSet dtDataset;
        clsGenFunc objGenFunc = new clsGenFunc();

        public List<ReportingManagerInfo> objReportingManagerInfo { get; set; }

        public clsEmployeeMaster()
        {

        }


        /// <summary>
        /// Retrieves the tenant/client ID assigned to an employee.
        /// Uses the existing StaffSync database connection and OleDb parameter binding.
        /// </summary>
        public int GetEmployeeClientID(int employeeID)
        {
            if (employeeID <= 0)
                return 0;

            try
            {
                conn = dbStaffSync.openDBConnection();

                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = "SELECT ClientID FROM EmpMas WHERE EmpID = ?";
                    cmd.Parameters.Add("?", OleDbType.Integer).Value = employeeID;

                    object result = cmd.ExecuteScalar();
                    if (result == null || result == DBNull.Value)
                        return 0;

                    return Convert.ToInt32(result);
                }
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
        }

        // MERGE THIS METHOD INSIDE the existing dbStaffSync.clsEmployeeMaster class.
        // Do not create a second clsEmployeeMaster class or replace newer existing methods.

        /// <summary>
        /// Retrieves active, non-deleted and non-resigned employees for the
        /// supplied client. This method is intended for the WebStaffSync
        /// Employee Management read-only list. The client ID is supplied by
        /// the trusted IntegrationService controller after resolving it from
        /// the authenticated employee; it is never accepted from the browser.
        /// </summary>
        public List<ReportingManagerInfo> GetActiveEmployeesByClientID(int clientId)
        {
            if (clientId <= 0)
                return new List<ReportingManagerInfo>();

            var employees = new List<ReportingManagerInfo>();
            var dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();
                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = @"SELECT
                                                EmpMas.EmpID,
                                                EmpMas.EmpCode,
                                                EmpMas.EmpName,
                                                PersonalInfoMas.DOB,
                                                DesigMas.DesignationTitle,
                                                PersonalInfoMas.DOJ,
                                                DepMas.DepartmentTitle,
                                                PersonalInfoMas.ContactNumber1,
                                                PersonalInfoMas.ContactNumber2
                                            FROM
                                                (
                                                    (
                                                        (
                                                            (
                                                                EmpMas
                                                                INNER JOIN ClientMas ON EmpMas.ClientID = ClientMas.ClientID
                                                            )
                                                            INNER JOIN DepMas ON EmpMas.DepartmentID = DepMas.DepartmentID
                                                        )
                                                        INNER JOIN DesigMas ON EmpMas.EmpDesignationID = DesigMas.DesignationID
                                                    )
                                                    INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID
                                                )
                                            WHERE
                                                EmpMas.EmpID > 1
                                                AND EmpMas.IsActive = True
                                                AND EmpMas.IsDeleted = False
                                                AND EmpMas.ResignedStatus = False
                                                AND PersonalInfoMas.GoldProfile = False
                                                AND ClientMas.ClientID = ?
                                            ORDER BY
                                                EmpMas.EmpID;";
                    cmd.Parameters.Add(" ? ", OleDbType.Integer).Value = clientId;
                    using (var adapter = new OleDbDataAdapter(cmd))
                    {
                        adapter.Fill(dt);
                    }
                }

                string json = JsonConvert.SerializeObject(dt);
                employees = JsonConvert.DeserializeObject<List<ReportingManagerInfo>>(json)
                            ?? new List<ReportingManagerInfo>();
                return employees;
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
        }

        public List<ReportingManagerInfo> getCompleteEmployeesList()
        {
            List<ReportingManagerInfo> employeesList = new List<ReportingManagerInfo>();

            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "SELECT * FROM EmpMasInfo WHERE IsActive = true AND IsDeleted = false and ClientID = " + CurrentUser.ClientID + " ORDER BY EmpID Asc";
                strQuery = @"SELECT
                                    EmpMas.EmpID,
                                    EmpMas.EmpCode,
                                    EmpMas.EmpName,
                                    PersonalInfoMas.DOB,
                                    DesigMas.DesignationTitle,
                                    PersonalInfoMas.DOJ,
                                    DepMas.DepartmentTitle,
                                    PersonalInfoMas.ContactNumber1,
                                    PersonalInfoMas.ContactNumber2
                                FROM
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
                                WHERE
                                    (
                                        ((EmpMas.EmpID) > 1)
                                        AND ((EmpMas.IsActive) = True)
                                        AND ((EmpMas.IsDeleted) = False)
                                        AND ((EmpMas.ResignedStatus) = False)
                                        AND ((PersonalInfoMas.GoldProfile) = False)
                                        AND ((ClientMas.ClientID) = " + CurrentUser.ClientID + @")
                                    )
                                ORDER BY
                                    EmpMas.EmpID;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                employeesList = JsonConvert.DeserializeObject<List<ReportingManagerInfo>>(DataTableToJSon);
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

            return employeesList;
        }

        public List<EmpStateAndGenderInfo> getEmpStateAndGenderInfo(int txtEmpID)
        {
            List<EmpStateAndGenderInfo> EmpStateAndGenderInfoList = new List<EmpStateAndGenderInfo>();

            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "SELECT " +
                                        " StateMas.StateID, " +
                                        " SexMas.SexID, " +
                                        " EmpMas.EmpID " +
                                    " FROM " +
                                        " StateMas " +
                                        " INNER JOIN ( " +
                                            " AddressMas " +
                                            " INNER JOIN ( " +
                                                " SexMas " +
                                                " INNER JOIN ( " +
                                                    " EmpMas " +
                                                    " INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID " +
                                                " ) ON SexMas.SexID = PersonalInfoMas.SexID " +
                                            " ) ON AddressMas.AddressID = PersonalInfoMas.CurAddressID " +
                                        " ) ON StateMas.StateID = AddressMas.StateID " +
                                    " WHERE " +
                                        " (((EmpMas.EmpID) = " + txtEmpID + "))";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                EmpStateAndGenderInfoList = JsonConvert.DeserializeObject<List<EmpStateAndGenderInfo>>(DataTableToJSon);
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

            if (EmpStateAndGenderInfoList.Count > 0)
                return EmpStateAndGenderInfoList;
            else
                return new List<EmpStateAndGenderInfo>();
        }

        public DataTable GetEmployeeList()
        {
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT * FROM EMPMas WHERE IsActive = true AND IsDeleted = false";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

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

            return dt;
        }

        public DataTable GetEmployeeList(string filterText)
        {
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT * FROM EMPMas WHERE IsActive = true AND IsDeleted = false AND EmpName LIKE '" + filterText + "%'";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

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

            return dt;
        }

        public List<LoggedInUser> getMyEmployeeInformation(int txtEmpID)
        {
            List<LoggedInUser> objEmployeePaySlipList = new List<LoggedInUser>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "SELECT " +
                                        "EmpMas.EmpID, " +
                                        "EmpMas.EmpCode, " +
                                        "EmpMas.EmpName, " +
                                        "DesigMas.DesignationTitle, " +
                                        "DepMas.DepartmentTitle, " +
                                        "BloodGroupMas.BloodGroupTitle, " +
                                        "PersonalInfoMas.DOB AS DOB, " +
                                        "PersonalInfoMas.DOJ AS DOJ, " +
                                        "AddressMas.Address1, " +
                                        "AddressMas.Address2, " +
                                        "AddressMas.Area, " +
                                        "AddressMas.City, " +
                                        "StateMas.StateTitle, " +
                                        "AddressMas.PIN, " +
                                        "CountryMas.CountryTitle, " +
                                        "SexMas.SexTitle, " +
                                        "NomineeMas.NomineePerson, " +
                                        "RelationShipMas.RelationShipTitle, " +
                                        "PersonalInfoMas.ContactNumber1, " +
                                        "PersonalInfoMas.ContactNumber2, " +
                                        "EmpBankInfo.EmpACNumber, " +
                                        "BankMasInfo.BankName, " +
                                        "BankMasInfo.BankAddress, " +
                                        "BankMasInfo.IFSCCode, " +
                                        "LeaveMas.BalanceLeaves " +
                                    "FROM " +
                                        "(" +
                                            "RelationShipMas " +
                                            "INNER JOIN(" +
                                                "(" +
                                                    "StateMas " +
                                                    "INNER JOIN ( " +
                                                        "SexMas " +
                                                        "INNER JOIN ( " +
                                                            "(" +
                                                                "(" +
                                                                    "DesigMas " +
                                                                    "INNER JOIN ( " +
                                                                        "DepMas " +
                                                                        "INNER JOIN ( " +
                                                                            "BloodGroupMas " +
                                                                            "INNER JOIN EmpMas ON BloodGroupMas.BloodGroupID = EmpMas.BloodGroupID " +
                                                                        ") ON DepMas.DepartmentID = EmpMas.DepartmentID " +
                                                                    ") ON DesigMas.DesignationID = EmpMas.EmpDesignationID " +
                                                                ") " +
                                                                "INNER JOIN LeaveMas ON EmpMas.EmpID = LeaveMas.EmpID " +
                                                            ") " +
                                                            "INNER JOIN(" +
                                                                "CountryMas " +
                                                                "INNER JOIN ( " +
                                                                    "AddressMas " +
                                                                    "INNER JOIN PersonalInfoMas ON AddressMas.AddressID = PersonalInfoMas.PerAddressID " +
                                                                ") ON CountryMas.CountryID = AddressMas.CountryID " +
                                                            ") ON EmpMas.EmpID = PersonalInfoMas.EmpID " +
                                                        ") ON SexMas.SexID = PersonalInfoMas.SexID " +
                                                    ") ON StateMas.StateID = AddressMas.StateID " +
                                                ") " +
                                                "INNER JOIN NomineeMas ON EmpMas.EmpID = NomineeMas.EmpID " +
                                            ") ON RelationShipMas.RelationShipID = NomineeMas.RelationShipID " +
                                        ") " +
                                        "INNER JOIN ( " +
                                            "BankMasInfo " +
                                            "INNER JOIN EmpBankInfo ON BankMasInfo.BankID = EmpBankInfo.BankID " +
                                        ") ON EmpMas.EmpID = EmpBankInfo.EmpID " +
                                    "WHERE " +
                                        "(((EmpMas.EmpID) = " + txtEmpID + ")); ";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objEmployeePaySlipList = JsonConvert.DeserializeObject<List<LoggedInUser>>(DataTableToJSon);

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

            return objEmployeePaySlipList;
        }

        public EmployeeInfo GetSelectedEmployeeInfo(int EmployeeID)
        {
            EmployeeInfo employeeInfo = new EmployeeInfo();

            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT * FROM EmpMas WHERE EmpID = " + EmployeeID + "";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                List<EmployeeInfo> objEmployeeInfo = JsonConvert.DeserializeObject<List<EmployeeInfo>>(DataTableToJSon);
                if (objEmployeeInfo.Count > 0)
                {
                    employeeInfo.EmpID = objEmployeeInfo[0].EmpID;
                    employeeInfo.EmpCode = objEmployeeInfo[0].EmpCode;
                    employeeInfo.EmpName = objEmployeeInfo[0].EmpName;
                    employeeInfo.EmpDesignationID = objEmployeeInfo[0].EmpDesignationID;
                    employeeInfo.DesignationTitle = objEmployeeInfo[0].DesignationTitle;
                    employeeInfo.EmpRepManID = objEmployeeInfo[0].EmpRepManID;
                    employeeInfo.DepartmentID = objEmployeeInfo[0].DepartmentID;
                    employeeInfo.DepartmentTitle = objEmployeeInfo[0].DepartmentTitle;
                    employeeInfo.BloodGroupID = objEmployeeInfo[0].BloodGroupID;
                    employeeInfo.IsActive = objEmployeeInfo[0].IsActive;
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

            return employeeInfo;
        }

        public ReportingManagerInfo GetEmployeesList()
        {
            ReportingManagerInfo reportingManagerInfo = new ReportingManagerInfo();

            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT * FROM EMPMasInfo ORDER BY EmpID;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                List<ReportingManagerInfo> objReportingManagerInfo = JsonConvert.DeserializeObject<List<ReportingManagerInfo>>(DataTableToJSon);
                if (objReportingManagerInfo.Count > 0)
                {
                    reportingManagerInfo.EmpID = objReportingManagerInfo[0].EmpID;
                    reportingManagerInfo.EmpCode = objReportingManagerInfo[0].EmpCode;
                    reportingManagerInfo.EmpName = objReportingManagerInfo[0].EmpName;
                    reportingManagerInfo.DesignationTitle = objReportingManagerInfo[0].DesignationTitle;
                    reportingManagerInfo.DepartmentTitle = objReportingManagerInfo[0].DepartmentTitle;
                    reportingManagerInfo.ContactNumber1 = objReportingManagerInfo[0].ContactNumber1;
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

            return reportingManagerInfo;
        }

        public ReportingManagerInfo GetReportingManagerInfo(int EmployeeID)
        {
            ReportingManagerInfo reportingManagerInfo = new ReportingManagerInfo();

            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT * FROM EMPMasInfo WHERE EmpID = " + EmployeeID + "";
                //EmpID, EmpCode, EmpName, DesignationTitle, Department, ContactNumber1

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                List<ReportingManagerInfo> objReportingManagerInfo = JsonConvert.DeserializeObject<List<ReportingManagerInfo>>(DataTableToJSon);
                if (objReportingManagerInfo.Count > 0)
                {
                    reportingManagerInfo.EmpID = objReportingManagerInfo[0].EmpID;
                    reportingManagerInfo.EmpCode = objReportingManagerInfo[0].EmpCode;
                    reportingManagerInfo.EmpName = objReportingManagerInfo[0].EmpName;
                    reportingManagerInfo.DesignationTitle = objReportingManagerInfo[0].DesignationTitle;
                    reportingManagerInfo.DepartmentTitle = objReportingManagerInfo[0].DepartmentTitle;
                    reportingManagerInfo.ContactNumber1 = objReportingManagerInfo[0].ContactNumber1;
                    reportingManagerInfo.ContactNumber2 = objReportingManagerInfo[0].ContactNumber2;
                    reportingManagerInfo.StateID = objReportingManagerInfo[0].StateID;
                    reportingManagerInfo.SexID = objReportingManagerInfo[0].SexID;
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

            return reportingManagerInfo;
        }

        public List<EmployeeBirthdayInfo> GetEmployeeBirthdayList()
        {
            List<EmployeeBirthdayInfo> objEmployeeBirthdayList = new List<EmployeeBirthdayInfo>();

            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " +
                                        " EmpMas.EmpID, " +
                                        " EmpMas.EmpCode, " +
                                        " EmpMas.EmpName, " +
                                        " DesigMas.DesignationTitle, " +
                                        " DepMas.DepartmentTitle, " +
                                        " EmpMas.IsActive, " +
                                        " EmpMas.IsDeleted, " +
                                        " PersonalInfoMas.PersonalInfoID, " +
                                        " PersonalInfoMas.DOB, " +
                                        " PersonalInfoMas.ContactNumber2, " +
                                        " ClientMas.ClientID, " +
                                        " ClientMas.IsActive, " +
                                        " ClientMas.IsDeleted " +
                                    " FROM " +
                                        " ( " +
                                            " DesigMas " +
                                            " INNER JOIN ( " +
                                                " DepMas " +
                                                " INNER JOIN ( " +
                                                    " ClientMas " +
                                                    " INNER JOIN EmpMas ON ClientMas.ClientID = EmpMas.ClientID " +
                                                " ) ON DepMas.DepartmentID = EmpMas.DepartmentID " +
                                            " ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID " +
                                        " ) " +
                                        " INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID " +
                                    " WHERE " +
                                        " ( " +
                                            " ((EmpMas.IsActive) = True) " +
                                            " AND ((EmpMas.IsDeleted) = False) " +
                                            " AND ((PersonalInfoMas.DOB) = #" + DateTime.Today.ToString("dd-MMM-yyyy") + "#) " +
                                            " AND ((ClientMas.IsActive) = True) " +
                                            " AND ((ClientMas.IsDeleted) = False) " +
                                        " ) " +
                                    " ORDER BY " +
                                        " EmpMas.EmpID, " +
                                        " ClientMas.ClientID";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objEmployeeBirthdayList = JsonConvert.DeserializeObject<List<EmployeeBirthdayInfo>>(DataTableToJSon);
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

            return objEmployeeBirthdayList;
        }

        public List<EmployeeWorkProbationCompletionInfo> GetEmployeeProbationCompletionList()
        {
            List<EmployeeWorkProbationCompletionInfo> objEmployeeWorkProbationCompletionList = new List<EmployeeWorkProbationCompletionInfo>();

            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " +
                                        " EmpMas.EmpID, " +
                                        " EmpMas.EmpCode, " +
                                        " EmpMas.EmpName, " +
                                        " DesigMas.DesignationTitle, " +
                                        " DepMas.DepartmentTitle, " +
                                        " EmpMas.IsActive, " +
                                        " EmpMas.IsDeleted, " +
                                        " PersonalInfoMas.PersonalInfoID, " +
                                        " PersonalInfoMas.DOJ, " +
                                        " PersonalInfoMas.ContactNumber2, " +
                                        " ClientMas.ClientID, " +
                                        " ClientMas.IsActive, " +
                                        " ClientMas.IsDeleted " +
                                    " FROM " +
                                        " ( " +
                                            " DesigMas " +
                                            " INNER JOIN ( " +
                                                " DepMas " +
                                                " INNER JOIN ( " +
                                                    " ClientMas " +
                                                    " INNER JOIN EmpMas ON ClientMas.ClientID = EmpMas.ClientID " +
                                                " ) ON DepMas.DepartmentID = EmpMas.DepartmentID " +
                                            " ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID " +
                                        " ) " +
                                        " INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID " +
                                    " WHERE " +
                                        " ( " +
                                            " ((EmpMas.IsActive) = True) " +
                                            " AND ((EmpMas.IsDeleted) = False) " +
                                            " AND ((PersonalInfoMas.DOJ) = #" + DateTime.Today.ToString("dd-MMM-yyyy") + "#) " +
                                            " AND ((ClientMas.IsActive) = True) " +
                                            " AND ((ClientMas.IsDeleted) = False) " +
                                        " ) " +
                                    " ORDER BY " +
                                        " EmpMas.EmpID, " +
                                        " ClientMas.ClientID";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objEmployeeWorkProbationCompletionList = JsonConvert.DeserializeObject<List<EmployeeWorkProbationCompletionInfo>>(DataTableToJSon);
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

            return objEmployeeWorkProbationCompletionList;
        }

        public List<ConfirmationOfEmploymentInfo> GetEmployeeConfirmationOfEmploymentList()
        {
            List<ConfirmationOfEmploymentInfo> objConfirmationOfEmploymentList = new List<ConfirmationOfEmploymentInfo>();

            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " +
                                        " EmpMas.EmpID, " +
                                        " EmpMas.EmpCode, " +
                                        " EmpMas.EmpName, " +
                                        " DesigMas.DesignationTitle, " +
                                        " DepMas.DepartmentTitle, " +
                                        " EmpMas.IsActive, " +
                                        " EmpMas.IsDeleted, " +
                                        " PersonalInfoMas.PersonalInfoID, " +
                                        " PersonalInfoMas.DOJ, " +
                                        " PersonalInfoMas.ContactNumber2, " +
                                        " ClientMas.ClientID, " +
                                        " ClientMas.IsActive, " +
                                        " ClientMas.IsDeleted " +
                                    " FROM " +
                                        " ( " +
                                            " DesigMas " +
                                            " INNER JOIN ( " +
                                                " DepMas " +
                                                " INNER JOIN ( " +
                                                    " ClientMas " +
                                                    " INNER JOIN EmpMas ON ClientMas.ClientID = EmpMas.ClientID " +
                                                " ) ON DepMas.DepartmentID = EmpMas.DepartmentID " +
                                            " ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID " +
                                        " ) " +
                                        " INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID " +
                                    " WHERE " +
                                        " ( " +
                                            " ((EmpMas.IsActive) = True) " +
                                            " AND ((EmpMas.IsDeleted) = False) " +
                                            " AND ((PersonalInfoMas.DOJ) = #" + DateTime.Today.ToString("dd-MMM-yyyy") + "#) " +
                                            " AND ((ClientMas.IsActive) = True) " +
                                            " AND ((ClientMas.IsDeleted) = False) " +
                                        " ) " +
                                    " ORDER BY " +
                                        " EmpMas.EmpID, " +
                                        " ClientMas.ClientID";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objConfirmationOfEmploymentList = JsonConvert.DeserializeObject<List<ConfirmationOfEmploymentInfo>>(DataTableToJSon);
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

            return objConfirmationOfEmploymentList;
        }


        public List<EmployeeWorkAnniversaryInfo> GetEmployeeAnniversaryList()
        {
            List<EmployeeWorkAnniversaryInfo> objEmployeeWorkAnniversaryList = new List<EmployeeWorkAnniversaryInfo>();

            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " +
                                        " EmpMas.EmpID, " +
                                        " EmpMas.EmpCode, " +
                                        " EmpMas.EmpName, " +
                                        " DesigMas.DesignationTitle, " +
                                        " DepMas.DepartmentTitle, " +
                                        " EmpMas.IsActive, " +
                                        " EmpMas.IsDeleted, " +
                                        " PersonalInfoMas.PersonalInfoID, " +
                                        " PersonalInfoMas.DOJ, " +
                                        " PersonalInfoMas.ContactNumber2, " +
                                        " ClientMas.ClientID, " +
                                        " ClientMas.IsActive, " +
                                        " ClientMas.IsDeleted " +
                                    " FROM " +
                                        " ( " +
                                            " DesigMas " +
                                            " INNER JOIN ( " +
                                                " DepMas " +
                                                " INNER JOIN ( " +
                                                    " ClientMas " +
                                                    " INNER JOIN EmpMas ON ClientMas.ClientID = EmpMas.ClientID " +
                                                " ) ON DepMas.DepartmentID = EmpMas.DepartmentID " +
                                            " ) ON DesigMas.DesignationID = EmpMas.EmpDesignationID " +
                                        " ) " +
                                        " INNER JOIN PersonalInfoMas ON EmpMas.EmpID = PersonalInfoMas.EmpID " +
                                    " WHERE " +
                                        " ( " +
                                            " ((EmpMas.IsActive) = True) " +
                                            " AND ((EmpMas.IsDeleted) = False) " +
                                            " AND ((PersonalInfoMas.DOJ) = #" + DateTime.Today.ToString("dd-MMM-yyyy") + "#) " +
                                            " AND ((ClientMas.IsActive) = True) " +
                                            " AND ((ClientMas.IsDeleted) = False) " +
                                        " ) " +
                                    " ORDER BY " +
                                        " EmpMas.EmpID, " +
                                        " ClientMas.ClientID";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objEmployeeWorkAnniversaryList = JsonConvert.DeserializeObject<List<EmployeeWorkAnniversaryInfo>>(DataTableToJSon);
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

            return objEmployeeWorkAnniversaryList;
        }

        public int InsertEmployeeMaster(int txtEmployeeID, string txtEmployeeCode, string txtEmployeeTitle, int txtEmployeeDesignationID, int txtReportingManagerID, int txtEmployeeDepartmentID, int txtEmployeeBloodGroupID, bool IsActive, bool IsDeleted, int txtClientID)
        {
            int affectedRows = 0;
            try
            {

                Response<int> empID = objGenFunc.getMaxRowCount("EmpMas", "EmpID");
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("EmpMas", "EmpCode", txtClientID);

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO EmpMas (EmpID, EmpCode, EmpName, EmpDesignationID, EmpRepManID, DepartmentID, BloodGroupID, IsActive, IsDeleted, ClientID, ResignedStatus) VALUES " +
                 "(" + empID.Data + ",'" + "EMP-" + (maxRowCount.Data).ToString().PadLeft(4, '0').Trim() + "','" + txtEmployeeTitle.Trim() + "'," + txtEmployeeDesignationID + "," + txtReportingManagerID +
                 "," + txtEmployeeDepartmentID + "," + txtEmployeeBloodGroupID + "," + IsActive + "," + IsDeleted + "," + txtClientID + ", False)";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = empID.Data;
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

        public int UpdateEmployeeMaster(int txtEmployeeID, string txtEmployeeCode, string txtEmployeeTitle, int txtEmployeeDesignationID, int txtReportingManagerID, int txtEmployeeDepartmentID, int txtEmployeeBloodGroupID, bool IsActive, bool IsDeleted, int txtClientID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE EmpMas SET EmpCode = '" + txtEmployeeCode + "', EmpName = '" + txtEmployeeTitle + "', EmpDesignationID = " + txtEmployeeDesignationID + ", EmpRepManID = " + txtReportingManagerID + ", DepartmentID = " + txtEmployeeDepartmentID + ", BloodGroupID = " + txtEmployeeBloodGroupID + ", IsActive = " + IsActive + ", ClientID = " + txtClientID +
                 " WHERE EmpID = " + txtEmployeeID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = txtEmployeeID;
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

        public int DeleteEmployeeMaster(int txtEmployeeID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "DELETE FROM EmpMas WHERE EmpID = " + txtEmployeeID;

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

        public int UpdateResginationStatus(int txtEmployeeID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE EmpMas SET ResignedStatus = True WHERE EmpID = " + txtEmployeeID;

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
        /// <summary>Tenant-scoped, parameterized employee activation update for WebStaffSync.</summary>
        public int SetEmployeeActiveStatusForClient(int employeeId, int clientId, bool isActive)
        {
            if (employeeId <= 1 || clientId <= 0) return 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = "UPDATE EmpMas SET IsActive = ? WHERE EmpID = ? AND ClientID = ? AND IsDeleted = False";
                    cmd.Parameters.Add("@active", OleDbType.Boolean).Value = isActive;
                    cmd.Parameters.Add("@employeeId", OleDbType.Integer).Value = employeeId;
                    cmd.Parameters.Add("@clientId", OleDbType.Integer).Value = clientId;
                    return cmd.ExecuteNonQuery();
                }
            }
            finally { conn = dbStaffSync.closeDBConnection(); }
        }

        /// <summary>Tenant-scoped, parameterized hard delete. Related-record constraints are left intact.</summary>
        public int DeleteEmployeeForClient(int employeeId, int clientId)
        {
            if (employeeId <= 1 || clientId <= 0) return 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = "DELETE FROM EmpMas WHERE EmpID = ? AND ClientID = ?";
                    cmd.Parameters.Add("@employeeId", OleDbType.Integer).Value = employeeId;
                    cmd.Parameters.Add("@clientId", OleDbType.Integer).Value = clientId;
                    return cmd.ExecuteNonQuery();
                }
            }
            finally { conn = dbStaffSync.closeDBConnection(); }
        }

    }

    //public class EmployeeInfo
    //{
    //    public int EmpID { get; set; }
    //    public string EmpCode { get; set; }
    //    public string EmpName { get; set; }
    //    public int EmpDesignationID { get; set; }
    //    public string DesignationTitle { get; set; }
    //    public int EmpRepManID { get; set; }
    //    public int DepartmentID { get; set; }
    //    public string DepartmentTitle { get; set; }
    //    public int BloodGroupID { get; set; }
    //    public string BloodGroupTitle { get; set; }
    //    public bool IsActive { get; set; }
    //    public bool IsDeleted { get; set; }
    //}

    //public class ReportingManagerInfo
    //{
    //    public int EmpID { get; set; }

    //    [DisplayName("Employee Code")]
    //    public string EmpCode { get; set; }

    //    [DisplayName("Employee Name")]
    //    public string EmpName { get; set; }

    //    [DisplayName("Designation")]
    //    public string DesignationTitle { get; set; }

    //    [DisplayName("Department")]
    //    public string DepartmentTitle { get; set; }

    //    [DisplayName("Contact Number")]
    //    public string ContactNumber1 { get; set; }

    //    [DisplayName("Mail ID")]
    //    public string ContactNumber2 { get; set; }
    //}
}

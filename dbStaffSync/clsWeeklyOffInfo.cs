//using C1.Framework;
using ModelStaffSync;
using Newtonsoft.Json;
//using Org.BouncyCastle.Asn1.X509;
using System;
using System.Collections.Generic;
using System.ComponentModel;
//using System.ComponentModel.DataAnnotations;
using System.Data;
//using System.Data.Entity.ModelConfiguration.Conventions;
using System.Data.OleDb;
using System.Linq;
using System.Text;

namespace dbStaffSync
{
    public class clsWeeklyOffInfo
    {
        dbStaffSync dbStaffSync = new dbStaffSync();
        OleDbConnection conn = null;
        DataSet dtDataset;
        clsGenFunc objGenFunc = new clsGenFunc();

        public clsWeeklyOffInfo() { 

        }

        public List<WklyOffProfileMasInfo> getWklyOffProfileMasInfoList(string txtWklyOffTitle)
        {
            DataTable dt = new DataTable();
            List<WklyOffProfileMasInfo> objWklyOffProfileMasInfoList = new List<WklyOffProfileMasInfo>();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "";
                if(string.IsNullOrEmpty(txtWklyOffTitle))
                    strQuery = @"SELECT
                                    W.WklyOffMasID,
                                    W.WklyOffCode,
                                    W.WklyOffTitle,
                                    W.WklyOffEffectiveDate,
                                    IIf(
                                        D1.WklyOffDetID Is Null,
                                        """",
                                        Switch(
                                            D1.WklyOffDay = 1, ""Monday"",
                                            D1.WklyOffDay = 2, ""Tuesday"",
                                            D1.WklyOffDay = 3, ""Wednesday"",
                                            D1.WklyOffDay = 4, ""Thursday"",
                                            D1.WklyOffDay = 5, ""Friday"",
                                            D1.WklyOffDay = 6, ""Saturday"",
                                            D1.WklyOffDay = 7, ""Sunday""
                                        )
                                    )
                                    &
                                    IIf(
                                        D2.WklyOffDetID Is Null,
                                        """",
                                        "", "" &
                                        Switch(
                                            D2.WklyOffDay = 1, ""Monday"",
                                            D2.WklyOffDay = 2, ""Tuesday"",
                                            D2.WklyOffDay = 3, ""Wednesday"",
                                            D2.WklyOffDay = 4, ""Thursday"",
                                            D2.WklyOffDay = 5, ""Friday"",
                                            D2.WklyOffDay = 6, ""Saturday"",
                                            D2.WklyOffDay = 7, ""Sunday""
                                        )
                                    ) AS WklyOffDays
                                FROM
                                    (
                                        WklyOffProfileInfo AS W
                                        LEFT JOIN WklyOffProfileDetails AS D1
                                            ON W.WklyOffMasID = D1.WklyOffMasID
                                    )
                                    LEFT JOIN WklyOffProfileDetails AS D2
                                        ON D1.WklyOffMasID = D2.WklyOffMasID
                                        AND D1.WklyOffDay < D2.WklyOffDay
                                WHERE
                                    W.IsActive = True
                                    AND W.IsDelete = False
                                    AND (
                                        D1.WklyOffDetID Is Null
                                        OR D2.WklyOffDetID Is Not Null
                                    )
                                ORDER BY
                                    W.WklyOffMasID;";
                else
                    strQuery ="SELECT " + 
                                        "WklyOffMasID, WklyOffCode, WklyOffTitle, WklyOffEffectiveDate " +
                                  " FROM " + 
                                        " WklyOffProfileInfo " + 
                                  " WHERE " + 
                                        "WklyOffTitle LIKE '" + txtWklyOffTitle + "%' AND IsActive = True AND IsDelete = False;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objWklyOffProfileMasInfoList = JsonConvert.DeserializeObject<List<WklyOffProfileMasInfo>>(DataTableToJSon);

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

            return objWklyOffProfileMasInfoList;
        }

        public int GetWklyOffTitleByTitle(string WklyOffTitle)
        {
            int selectedWklyOffID = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT WklyOffMasID FROM WklyOffProfileInfo WHERE WklyOffTitle = '" + WklyOffTitle + "'";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;

                cmd.Parameters.AddWithValue("@WklyOffTitle", WklyOffTitle.Trim());
                object result = cmd.ExecuteScalar();
                if (result != null && result != DBNull.Value)
                {
                    selectedWklyOffID = Convert.ToInt32(result);
                }
                else
                {
                    selectedWklyOffID = 0;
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

            return selectedWklyOffID;
        }

        public int InsertWeeklyOffInfo(string txtWklyOffCode, string txtWklyOffTitle, DateTime txtWklyOffEffectiveDate, bool IsActive, bool IsDelete)
        {
            int affectedRows = 0;
            try
            {
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("WklyOffProfileInfo", "WklyOffMasID");
                
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO WklyOffProfileInfo (WklyOffMasID, WklyOffCode, WklyOffTitle, WklyOffEffectiveDate, IsActive, IsDelete) VALUES " +
                 "(" + maxRowCount.Data + ",'" + "WOF-" + (maxRowCount.Data).ToString().PadLeft(4, '0').Trim() + "','" + txtWklyOffTitle + "','" + txtWklyOffEffectiveDate.ToString("dd-MMM-yyyy") + "'," + IsActive + "," + IsDelete + ")";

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

        public int UpdateWeeklyOffInfo(int txtWeeklyOffMasID, string txtWklyOffCode, string txtWklyOffTitle, DateTime txtWklyOffEffectiveDate, bool IsActive, bool IsDelete)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE WklyOffProfileInfo SET " + 
                                " WklyOffCode = '" + txtWklyOffCode + "', WklyOffTitle = '" +  txtWklyOffTitle + "', WklyOffEffectiveDate = '" + txtWklyOffEffectiveDate.ToString("dd-MMM-yyyy") + "', IsActive = " + IsActive + ", IsDelete = " + IsDelete + 
                                " WHERE " + 
                                " WklyOffMasID = " + txtWeeklyOffMasID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = affectedRows;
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

        public int DeleteWeeklyOffInfo(int txtWeeklyOffMasID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                //LeaveDuration = 0,
                string strQuery = "DELETE FROM WklyOffProfileInfo WHERE WklyOffMasID = " + txtWeeklyOffMasID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = affectedRows;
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

        public List<WklyOffProfileDetailsInfo> getWeeklyOffDetailsInfo(int txtWklyOffMasID)
        {
            DataTable dt = new DataTable();
            List<WklyOffProfileDetailsInfo> objWklyOffProfileDetailsInfoList = new List<WklyOffProfileDetailsInfo>();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " + 
                                    " WklyOffDetID, WklyOffDay, WklyOffOrderID " + 
                                  " FROM " + 
                                    " WklyOffProfileDetails " + 
                                  " WHERE " + 
                                    " (((WklyOffMasID) = " + txtWklyOffMasID + ")) " + 
                                  " ORDER BY " + 
                                    " WklyOffDetID, WklyOffOrderID ASC";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objWklyOffProfileDetailsInfoList = JsonConvert.DeserializeObject<List<WklyOffProfileDetailsInfo>>(DataTableToJSon);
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

            return objWklyOffProfileDetailsInfoList;
        }

        public List<EmployeeWklyOffInfo> getEmployeeSpecificWeeklyOffMasterInfo(int txtEmpID)
        {
            DataTable dt = new DataTable();
            List<EmployeeWklyOffInfo> objEmployeeWklyOffInfoList = new List<EmployeeWklyOffInfo>();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " + 
                                        " WeeklyOffID, WklyOffMasID, EffectDateFrom " + 
                                        " FROM EmpWeeklyOff " +
                                  " WHERE " +
                                        " EmpID = " + txtEmpID + 
                                        " ORDER BY WeeklyOffID, EffectDateFrom ASC";

                strQuery = @"SELECT
                                EmpWeeklyOff.WeeklyOffID,
                                WklyOffProfileInfo.WklyOffTitle,
                                EmpWeeklyOff.WklyOffMasID,
                                EmpWeeklyOff.EffectDateFrom
                            FROM
                                WklyOffProfileInfo
                                INNER JOIN EmpWeeklyOff ON WklyOffProfileInfo.WklyOffMasID = EmpWeeklyOff.WklyOffMasID
                            WHERE
                                (((EmpWeeklyOff.[EmpID]) = " +  txtEmpID + @"))
                            ORDER BY
                                EmpWeeklyOff.WeeklyOffID,
                                EmpWeeklyOff.EffectDateFrom;";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objEmployeeWklyOffInfoList = JsonConvert.DeserializeObject<List<EmployeeWklyOffInfo>>(DataTableToJSon);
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

            return objEmployeeWklyOffInfoList;
        }

        public List<EmpSpecificWklyOffInfo> getEmployeeSpecificWeeklyOffInfo(int txtEmpID)
        {
            DataTable dt = new DataTable();
            List<EmpSpecificWklyOffInfo> objEmpSpecificWklyOffInfoList = new List<EmpSpecificWklyOffInfo>();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT " +
                                        " EmpMas.EmpID, " + 
                                        " WklyOffProfileInfo.WklyOffMasID, " + 
                                        " WklyOffProfileInfo.WklyOffTitle, " + 
                                        " WklyOffProfileDetails.WklyOffDetID, " + 
                                        " WklyOffProfileDetails.WklyOffDay " + 
                                    " FROM " + 
                                        " ( WklyOffProfileInfo INNER JOIN ( EmpMas INNER JOIN EmpWeeklyOff ON EmpMas.EmpID = EmpWeeklyOff.EmpID) ON WklyOffProfileInfo.WklyOffMasID = EmpWeeklyOff.WklyOffMasID ) " +
                                        " INNER JOIN WklyOffProfileDetails ON WklyOffProfileInfo.WklyOffMasID = WklyOffProfileDetails.WklyOffMasID " + 
                                    " WHERE " + 
                                        " (((EmpMas.EmpID) = " + txtEmpID + "))" +
                                    " ORDER BY " + 
                                        " WklyOffProfileDetails.WklyOffOrderID;";
                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objEmpSpecificWklyOffInfoList = JsonConvert.DeserializeObject<List<EmpSpecificWklyOffInfo>>(DataTableToJSon);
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

            return objEmpSpecificWklyOffInfoList;
        }

        public int InsertEmployeeSpecificWeeklyInfo(int txtEmpID, int txtWklyOffMasID, DateTime txtEffectDateFrom)
        {
            int affectedRows = 0;
            try
            {
                Response<int> maxRowCount =  objGenFunc.getMaxRowCount("EmpWeeklyOff", "WeeklyOffID");
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();
                string strQuery = "INSERT INTO EmpWeeklyOff (WeeklyOffID, EmpID, WklyOffMasID, EffectDateFrom) VALUES " +
                 "(" + maxRowCount.Data + "," + txtEmpID + "," + txtWklyOffMasID + ",'" + txtEffectDateFrom.ToString("dd-MMM-yyyy") + "')";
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

        public int UpdateEmployeeSpecificWeeklyInfo(int txtWeeklyOffID, int txtEmpID, int txtWklyOffMasID, DateTime txtEffectDateFrom)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();
                string strQuery = "UPDATE EmpWeeklyOff SET " +
                    " EmpID = " + txtEmpID + ", WklyOffMasID = " + txtWklyOffMasID + ", EffectDateFrom = '" + txtEffectDateFrom.ToString("dd-MMM-yyyy") + "' WHERE WeeklyOffID = " + txtWeeklyOffID;
                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = txtWeeklyOffID;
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

        public int DeleteEmployeeSpecificWeeklyInfo(int txtWeeklyOffID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();
                string strQuery = "DELETE FROM EmpWeeklyOff WHERE WeeklyOffID = " + txtWeeklyOffID;
                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = affectedRows;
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

        public int InsertWeeklyOffDetailInfo(int txtWklyOffMasID, int txtWklyOffDay, int txtWklyOffOrderID)
        {
            int affectedRows = 0;
            try
            {
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("WklyOffProfileDetails", "WklyOffDetID");

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "INSERT INTO WklyOffProfileDetails (WklyOffDetID, WklyOffMasID, WklyOffDay, WklyOffOrderID) VALUES " +
                 "(" + maxRowCount.Data + "," + txtWklyOffMasID + "," + txtWklyOffDay + "," + maxRowCount.Data + ")";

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

        public int UpdateWeeklyOffDetailInfo(int txtWklyOffDetID, int txtWklyOffMasID, int txtWklyOffDay, int txtWklyOffOrderID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE WklyOffProfileDetails SET " +
                    "WklyOffMasID = " + txtWklyOffMasID + ", WklyOffDay = " + txtWklyOffDay + ", WklyOffOrderID = " + txtWklyOffOrderID + " WHERE WklyOffDetID = " + txtWklyOffDetID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = affectedRows;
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

        public int DeleteWeeklyOffDetailInfo(int txtWklyOffDetID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "DELETE FROM WklyOffProfileDetails WHERE WklyOffDetID = " + txtWklyOffDetID;

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = affectedRows;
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
        // Returns one current Weekly Off assignment per employee.
        // The latest effective date wins; WeeklyOffID breaks ties when more than
        // one assignment has the same effective date. Future-dated rows are ignored.
        public Dictionary<int, int> GetCurrentWeeklyOffEmployeeCounts()
        {
            var employeeCounts = new Dictionary<int, int>();
            var latestAssignmentByEmployee = new Dictionary<int, int>();

            try
            {
                conn = dbStaffSync.openDBConnection();
                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"SELECT EmpID, WklyOffMasID, EffectDateFrom, WeeklyOffID
                                       FROM EmpWeeklyOff
                                       WHERE EffectDateFrom <= Date()
                                       ORDER BY EmpID ASC, EffectDateFrom DESC, WeeklyOffID DESC";

                    using (OleDbDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            if (reader["EmpID"] == DBNull.Value ||
                                reader["WklyOffMasID"] == DBNull.Value)
                                continue;

                            int employeeId = Convert.ToInt32(reader["EmpID"]);
                            int weeklyOffMasId = Convert.ToInt32(reader["WklyOffMasID"]);

                            // Rows are sorted newest-first for each employee.
                            // The first row is therefore their single current assignment.
                            if (!latestAssignmentByEmployee.ContainsKey(employeeId))
                                latestAssignmentByEmployee.Add(employeeId, weeklyOffMasId);
                        }
                    }
                }

                foreach (int weeklyOffMasId in latestAssignmentByEmployee.Values)
                {
                    if (employeeCounts.ContainsKey(weeklyOffMasId))
                        employeeCounts[weeklyOffMasId]++;
                    else
                        employeeCounts.Add(weeklyOffMasId, 1);
                }
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return employeeCounts;
        }

        // WebStaffSync master-list methods. Legacy desktop methods above remain unchanged.
        public DataTable GetAllWeeklyOffProfiles()
        {
            DataTable dt = new DataTable();
            try
            {
                conn = dbStaffSync.openDBConnection();
                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"SELECT WklyOffMasID, WklyOffCode, WklyOffTitle, WklyOffEffectiveDate, IsActive, IsDelete FROM WklyOffProfileInfo WHERE IsDelete = False ORDER BY WklyOffTitle";
                    using (OleDbDataAdapter da = new OleDbDataAdapter(cmd)) da.Fill(dt);
                }
            }
            finally { conn = dbStaffSync.closeDBConnection(); }
            return dt;
        }

        public int CreateWeeklyOffProfile(string title, DateTime effectiveDate, bool isActive)
        {
            int id = objGenFunc.getMaxRowCount("WklyOffProfileInfo", "WklyOffMasID").Data;
            conn = dbStaffSync.openDBConnection();
            try
            {
                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "INSERT INTO WklyOffProfileInfo (WklyOffMasID, WklyOffCode, WklyOffTitle, WklyOffEffectiveDate, IsActive, IsDelete) VALUES (?, ?, ?, ?, ?, ?)";
                    cmd.Parameters.AddWithValue("@id", id); cmd.Parameters.AddWithValue("@code", "WOF-" + id.ToString().PadLeft(4, '0'));
                    cmd.Parameters.AddWithValue("@title", title.Trim()); cmd.Parameters.AddWithValue("@date", effectiveDate);
                    cmd.Parameters.AddWithValue("@active", isActive); cmd.Parameters.AddWithValue("@deleted", false);
                    return cmd.ExecuteNonQuery() > 0 ? id : 0;
                }
            }
            finally { conn = dbStaffSync.closeDBConnection(); }
        }

        public int UpdateWeeklyOffProfile(int id, string title, DateTime effectiveDate, bool isActive)
        {
            conn = dbStaffSync.openDBConnection();
            try { using (OleDbCommand cmd = conn.CreateCommand()) {
                cmd.CommandText = "UPDATE WklyOffProfileInfo SET WklyOffTitle = ?, WklyOffEffectiveDate = ?, IsActive = ? WHERE WklyOffMasID = ? AND IsDelete = False";
                cmd.Parameters.AddWithValue("@title", title.Trim()); cmd.Parameters.AddWithValue("@date", effectiveDate); cmd.Parameters.AddWithValue("@active", isActive); cmd.Parameters.AddWithValue("@id", id); return cmd.ExecuteNonQuery();
            }} finally { conn = dbStaffSync.closeDBConnection(); }
        }

        public int SetWeeklyOffProfileStatus(int id, bool isActive)
        {
            conn = dbStaffSync.openDBConnection();
            try { using (OleDbCommand cmd = conn.CreateCommand()) { cmd.CommandText = "UPDATE WklyOffProfileInfo SET IsActive = ? WHERE WklyOffMasID = ? AND IsDelete = False"; cmd.Parameters.AddWithValue("@active", isActive); cmd.Parameters.AddWithValue("@id", id); return cmd.ExecuteNonQuery(); }}
            finally { conn = dbStaffSync.closeDBConnection(); }
        }

        public int SoftDeleteWeeklyOffProfile(int id)
        {
            conn = dbStaffSync.openDBConnection();
            try { using (OleDbCommand cmd = conn.CreateCommand()) { cmd.CommandText = "UPDATE WklyOffProfileInfo SET IsDelete = True, IsActive = False WHERE WklyOffMasID = ?"; cmd.Parameters.AddWithValue("@id", id); return cmd.ExecuteNonQuery(); }}
            finally { conn = dbStaffSync.closeDBConnection(); }
        }

    }
}

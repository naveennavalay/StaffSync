using ModelStaffSync;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Linq;
using System.Text;

namespace dbStaffSync
{
    public class clsDesignation
    {
        dbStaffSync dbStaffSync = new dbStaffSync();
        OleDbConnection conn = null;
        DataSet dtDataset;
        clsGenFunc objGenFunc = new clsGenFunc();

        public List<DesignationModel> GetDesignationList()
        {
            List<DesignationModel> objDesignationList = new List<DesignationModel>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT * FROM DesigMas WHERE IsActive = true AND IsDeleted = false";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.ExecuteNonQuery();

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string DataTableToJSon = "";
                DataTableToJSon = JsonConvert.SerializeObject(dt);
                objDesignationList = JsonConvert.DeserializeObject<List<DesignationModel>>(DataTableToJSon);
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

            return objDesignationList;
        }

        // Returns both active and inactive designations, excluding soft-deleted rows.
        // Existing GetDesignationList() behaviour is retained for desktop callers.
        public List<DesignationModel> GetAllDesignationList()
        {
            List<DesignationModel> objDesignationList = new List<DesignationModel>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                const string strQuery = "SELECT * FROM DesigMas WHERE IsDeleted = false ORDER BY DesignationTitle";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string dataTableToJson = JsonConvert.SerializeObject(dt);
                objDesignationList = JsonConvert.DeserializeObject<List<DesignationModel>>(dataTableToJson)
                    ?? new List<DesignationModel>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("GetAllDesignationList failed: {0}", ex);
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return objDesignationList;
        }

        public List<DesignationModel> GetDesignationList(string filterText)
        {
            List<DesignationModel> objDesignationList = new List<DesignationModel>();
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                const string strQuery =
                    "SELECT * FROM DesigMas " +
                    "WHERE IsActive = true AND IsDeleted = false AND DesignationTitle LIKE ?";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.Parameters.AddWithValue("@FilterText", "%" + (filterText ?? string.Empty).Trim() + "%");

                OleDbDataAdapter da = new OleDbDataAdapter(cmd);
                da.Fill(dt);

                string dataTableToJson = JsonConvert.SerializeObject(dt);
                objDesignationList = JsonConvert.DeserializeObject<List<DesignationModel>>(dataTableToJson)
                    ?? new List<DesignationModel>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("GetDesignationList filter failed: {0}", ex);
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return objDesignationList;
        }

        public string GetDesignationByID(int DesignationID)
        {
            string selectedDesignationTitle = string.Empty;

            try
            {
                conn = dbStaffSync.openDBConnection();

                const string strQuery =
                    "SELECT DesignationTitle FROM DesigMas WHERE DesignationID = ?";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.Parameters.AddWithValue("@DesignationID", DesignationID);

                object result = cmd.ExecuteScalar();
                if (result != null && result != DBNull.Value)
                    selectedDesignationTitle = Convert.ToString(result) ?? string.Empty;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("GetDesignationByID failed for {0}: {1}", DesignationID, ex);
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return selectedDesignationTitle;
        }

        public int GetDesignationByTitle(string DesignationTitle)
        {
            int selectedDesignationID = 0;

            try
            {
                conn = dbStaffSync.openDBConnection();

                const string strQuery =
                    "SELECT DesignationID FROM DesigMas " +
                    "WHERE DesignationTitle = ? AND IsDeleted = false";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.Parameters.AddWithValue("@DesignationTitle", (DesignationTitle ?? string.Empty).Trim());

                object result = cmd.ExecuteScalar();
                if (result != null && result != DBNull.Value)
                    selectedDesignationID = Convert.ToInt32(result);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("GetDesignationByTitle failed: {0}", ex);
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return selectedDesignationID;
        }

        public int InsertDesignation(string txtDesignationCode, string txtDesignationTitle, string txtDesignationInitial, bool IsActive, bool IsDeleted)
        {
            int insertedDesignationID = 0;

            try
            {
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("DesigMas", "DesignationID");
                if (maxRowCount == null || maxRowCount.Data <= 0)
                    return 0;

                insertedDesignationID = maxRowCount.Data;
                string generatedCode = "DSG-" + insertedDesignationID.ToString().PadLeft(4, '0');

                conn = dbStaffSync.openDBConnection();

                const string strQuery =
                    "INSERT INTO DesigMas " +
                    "(DesignationID, DesignationCode, DesignationTitle, DesignationInitial, IsActive, IsDeleted) " +
                    "VALUES (?, ?, ?, ?, ?, ?)";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.Parameters.AddWithValue("@DesignationID", insertedDesignationID);
                cmd.Parameters.AddWithValue("@DesignationCode", generatedCode);
                cmd.Parameters.AddWithValue("@DesignationTitle", (txtDesignationTitle ?? string.Empty).Trim());
                cmd.Parameters.AddWithValue("@DesignationInitial", (txtDesignationInitial ?? string.Empty).Trim().ToUpperInvariant());
                cmd.Parameters.AddWithValue("@IsActive", IsActive);
                cmd.Parameters.AddWithValue("@IsDeleted", IsDeleted);

                int affectedRows = cmd.ExecuteNonQuery();
                return affectedRows > 0 ? insertedDesignationID : 0;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("InsertDesignation failed: {0}", ex);
                return 0;
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }
        }

        public int UpdateDesignation(int txtDesignationID, string txtDesignationCode, string txtDesignationTitle, string txtDesignationInitial, bool IsActive, bool IsDeleted)
        {
            int affectedRows = 0;

            try
            {
                conn = dbStaffSync.openDBConnection();

                const string strQuery =
                    "UPDATE DesigMas SET DesignationCode = ?, DesignationTitle = ?, " +
                    "DesignationInitial = ?, IsActive = ?, IsDeleted = ? WHERE DesignationID = ?";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.Parameters.AddWithValue("@DesignationCode", (txtDesignationCode ?? string.Empty).Trim());
                cmd.Parameters.AddWithValue("@DesignationTitle", (txtDesignationTitle ?? string.Empty).Trim());
                cmd.Parameters.AddWithValue("@DesignationInitial", (txtDesignationInitial ?? string.Empty).Trim().ToUpperInvariant());
                cmd.Parameters.AddWithValue("@IsActive", IsActive);
                cmd.Parameters.AddWithValue("@IsDeleted", IsDeleted);
                cmd.Parameters.AddWithValue("@DesignationID", txtDesignationID);

                affectedRows = cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("UpdateDesignation failed for {0}: {1}", txtDesignationID, ex);
                return 0;
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return affectedRows;
        }

        public int DeleteDesignation(int txtDesignationID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE DesigMas SET IsDeleted = True WHERE DesignationID = " + txtDesignationID.ToString().Trim();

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
    }
}

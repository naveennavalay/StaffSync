using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Data;
using System.Linq;
using System.Text;

namespace dbStaffSync
{
    public class clsRelationship
    {
        dbStaffSync dbStaffSync = new dbStaffSync();
        OleDbConnection conn = null;
        DataSet dtDataset = null;
        clsGenFunc objGenFunc = new clsGenFunc();

        public DataTable GetRelationshipList()
        {
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT * FROM RelationshipMas WHERE IsDeleted = false";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;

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

        public DataTable GetRelationshipList(string filterText)
        {
            DataTable dt = new DataTable();

            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT * FROM RelationshipMas WHERE IsDeleted = false AND RelationshipTitle LIKE ?";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.Parameters.AddWithValue("@RelationshipTitle", (filterText ?? string.Empty).Trim() + "%");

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

        public int GetRelationshipTitleByTitle(string RelationshipTitle)
        {
            int selectedSkillID = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();

                string strQuery = "SELECT RelationshipID FROM RelationshipMas WHERE RelationshipTitle = ? AND IsDeleted = false";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.Parameters.AddWithValue("@RelationshipTitle", (RelationshipTitle ?? string.Empty).Trim());
                object result = cmd.ExecuteScalar();
                if (result != null && result != DBNull.Value)
                {
                    selectedSkillID = Convert.ToInt32(result);
                }
                else
                {
                    selectedSkillID = 0;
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

            return selectedSkillID;
        }

        public int InsertRelationship(string txtRelationshipCode, string txtRelationshipTitle, string txtRelationshipInitial, bool IsActive, bool IsDeleted)
        {
            int affectedRows = 0;
            try
            {
                Response<int> maxRowCount = objGenFunc.getMaxRowCount("RelationshipMas", "RelationshipID");
                if (maxRowCount == null || maxRowCount.Data <= 0)
                    return 0;

                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                // Preserve the existing desktop Relationship Master code convention.
                string relationshipCode = string.IsNullOrWhiteSpace(txtRelationshipCode)
                    ? "STT-" + maxRowCount.Data.ToString().PadLeft(4, '0').Trim()
                    : txtRelationshipCode.Trim();

                const string strQuery =
                    "INSERT INTO RelationshipMas " +
                    "(RelationshipID, RelationshipCode, RelationshipTitle, RelationshipInitial, IsActive, IsDeleted) " +
                    "VALUES (?, ?, ?, ?, ?, ?)";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.Parameters.AddWithValue("@RelationshipID", maxRowCount.Data);
                cmd.Parameters.AddWithValue("@RelationshipCode", relationshipCode);
                cmd.Parameters.AddWithValue("@RelationshipTitle", (txtRelationshipTitle ?? string.Empty).Trim());
                cmd.Parameters.AddWithValue("@RelationshipInitial", (txtRelationshipInitial ?? string.Empty).Trim());
                cmd.Parameters.AddWithValue("@IsActive", IsActive);
                cmd.Parameters.AddWithValue("@IsDeleted", IsDeleted);

                affectedRows = cmd.ExecuteNonQuery();
                if (affectedRows > 0)
                    affectedRows = maxRowCount.Data;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("InsertRelationship failed: {0}", ex);
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return affectedRows;
        }

        public int UpdateRelationship(int txtRelationshipID, string txtRelationshipCode, string txtRelationshipTitle, string txtRelationshipInitial, bool IsActive, bool IsDeleted)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                const string strQuery =
                    "UPDATE RelationshipMas SET RelationshipCode = ?, RelationshipTitle = ?, " +
                    "RelationshipInitial = ?, IsActive = ?, IsDeleted = ? WHERE RelationshipID = ?";

                OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = strQuery;
                cmd.Parameters.AddWithValue("@RelationshipCode", (txtRelationshipCode ?? string.Empty).Trim());
                cmd.Parameters.AddWithValue("@RelationshipTitle", (txtRelationshipTitle ?? string.Empty).Trim());
                cmd.Parameters.AddWithValue("@RelationshipInitial", (txtRelationshipInitial ?? string.Empty).Trim());
                cmd.Parameters.AddWithValue("@IsActive", IsActive);
                cmd.Parameters.AddWithValue("@IsDeleted", IsDeleted);
                cmd.Parameters.AddWithValue("@RelationshipID", txtRelationshipID);

                affectedRows = cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("UpdateRelationship failed for {0}: {1}", txtRelationshipID, ex);
            }
            finally
            {
                conn = dbStaffSync.closeDBConnection();
            }

            return affectedRows;
        }

        public int DeleteRelationship(int txtRelationshipID)
        {
            int affectedRows = 0;
            try
            {
                conn = dbStaffSync.openDBConnection();
                dtDataset = new DataSet();

                string strQuery = "UPDATE RelationshipMas SET IsDeleted = True WHERE RelationshipID = " + txtRelationshipID.ToString().Trim();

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

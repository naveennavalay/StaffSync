using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;

namespace dbStaffSync
{
    // Dashboard read-only data access. Does not change existing employee or leave workflows.
    // Written using C# 7.3-compatible syntax.
    public sealed class clsDashboardPeopleHighlights
    {
        private readonly dbStaffSync _db = new dbStaffSync();

        public List<DashboardPeopleEmployee> GetEmployees(int clientId)
        {
            var rows = new List<DashboardPeopleEmployee>();
            OleDbConnection conn = null;

            try
            {
                conn = _db.openDBConnection();

                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = @"
SELECT E.EmpID, E.EmpCode, E.EmpName, D.DepartmentTitle, G.DesignationTitle,
       P.DOB, P.DOJ
FROM (((ClientMas C INNER JOIN EmpMas E ON C.ClientID = E.ClientID)
 INNER JOIN DepMas D ON E.DepartmentID = D.DepartmentID)
 INNER JOIN DesigMas G ON E.EmpDesignationID = G.DesignationID)
 INNER JOIN PersonalInfoMas P ON E.EmpID = P.EmpID
WHERE C.ClientID = ?
 AND C.IsActive = True AND C.IsDeleted = False
 AND E.EmpID > 1 AND E.IsActive = True AND E.IsDeleted = False
 AND E.ResignedStatus = False AND P.GoldProfile = False
ORDER BY E.EmpName";

                    cmd.Parameters.Add("?", OleDbType.Integer).Value = clientId;

                    using (OleDbDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader != null && reader.Read())
                        {
                            rows.Add(new DashboardPeopleEmployee
                            {
                                EmpID = Convert.ToInt32(reader["EmpID"]),
                                EmpCode = Convert.ToString(reader["EmpCode"]) ?? "",
                                EmpName = Convert.ToString(reader["EmpName"]) ?? "",
                                DepartmentTitle = Convert.ToString(reader["DepartmentTitle"]) ?? "",
                                DesignationTitle = Convert.ToString(reader["DesignationTitle"]) ?? "",
                                DOB = reader["DOB"] == DBNull.Value
                                    ? (DateTime?)null
                                    : Convert.ToDateTime(reader["DOB"]),
                                DOJ = reader["DOJ"] == DBNull.Value
                                    ? (DateTime?)null
                                    : Convert.ToDateTime(reader["DOJ"])
                            });
                        }
                    }
                }
            }
            finally
            {
                if (conn != null)
                    conn = _db.closeDBConnection();
            }

            return rows;
        }

        public List<DashboardPeopleLeave> GetApprovedLeaveToday(int clientId, DateTime today)
        {
            var rows = new List<DashboardPeopleLeave>();
            OleDbConnection conn = null;

            try
            {
                conn = _db.openDBConnection();

                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = @"
SELECT E.EmpID, E.EmpName, L.LeaveTypeTitle,
       T.ActualLeaveDateFrom, T.ActualLeaveDateTo
FROM (((ClientMas C INNER JOIN EmpMas E ON C.ClientID = E.ClientID)
 INNER JOIN EmpLeaveTransMas T ON E.EmpID = T.EmpID)
 INNER JOIN LeaveTypeMas L ON T.LeaveTypeID = L.LeaveTypeID)
WHERE C.ClientID = ?
 AND C.IsActive = True AND C.IsDeleted = False
 AND E.EmpID > 1 AND E.IsActive = True AND E.IsDeleted = False
 AND E.ResignedStatus = False
 AND T.OrderID > 0 AND T.Canceled = False
 AND T.LeaveApprovalComments = 'Approved : Approved'
 AND T.LeaveRejectionComments = 'Not Rejected'
 AND T.ActualLeaveDateFrom <= ? AND T.ActualLeaveDateTo >= ?
ORDER BY E.EmpName";

                    cmd.Parameters.Add("?", OleDbType.Integer).Value = clientId;
                    cmd.Parameters.Add("?", OleDbType.Date).Value = today.Date;
                    cmd.Parameters.Add("?", OleDbType.Date).Value = today.Date;

                    using (OleDbDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader != null && reader.Read())
                        {
                            rows.Add(new DashboardPeopleLeave
                            {
                                EmpID = Convert.ToInt32(reader["EmpID"]),
                                EmpName = Convert.ToString(reader["EmpName"]) ?? "",
                                LeaveTypeTitle = Convert.ToString(reader["LeaveTypeTitle"]) ?? "",
                                ActualLeaveDateFrom = Convert.ToDateTime(reader["ActualLeaveDateFrom"]),
                                ActualLeaveDateTo = Convert.ToDateTime(reader["ActualLeaveDateTo"])
                            });
                        }
                    }
                }
            }
            finally
            {
                if (conn != null)
                    conn = _db.closeDBConnection();
            }

            return rows;
        }

        public int GetClientIdForEmployee(int employeeId)
        {
            OleDbConnection conn = null;

            try
            {
                conn = _db.openDBConnection();

                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = "SELECT ClientID FROM EmpMas WHERE EmpID = ? AND IsActive = True AND IsDeleted = False";
                    cmd.Parameters.Add("?", OleDbType.Integer).Value = employeeId;

                    object value = cmd.ExecuteScalar();
                    return value == null || value == DBNull.Value
                        ? 0
                        : Convert.ToInt32(value);
                }
            }
            finally
            {
                if (conn != null)
                    conn = _db.closeDBConnection();
            }
        }
    }
}

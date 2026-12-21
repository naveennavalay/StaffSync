using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;

namespace dbStaffSync
{
    /// <summary>Read-only organisation chart lookup using EmpMas.EmpRepManID.</summary>
    public sealed class clsOrganisationChart
    {
        private readonly dbStaffSync _db = new dbStaffSync();

        public OrganisationChartResponse GetForEmployee(int employeeId)
        {
            var result = new OrganisationChartResponse();
            if (employeeId <= 0) return result;

            OleDbConnection conn = null;
            try
            {
                conn = _db.openDBConnection();
                int clientId = 0;
                int reportingManagerId = 0;

                using (OleDbCommand cmd = conn.CreateCommand())
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandText = "SELECT ClientID, EmpRepManID FROM EmpMas WHERE EmpID = ? AND IsActive = True AND IsDeleted = False AND ResignedStatus = False";
                    cmd.Parameters.Add("?", OleDbType.Integer).Value = employeeId;
                    using (OleDbDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader == null || !reader.Read()) return result;
                        clientId = Convert.ToInt32(reader["ClientID"]);
                        reportingManagerId = reader["EmpRepManID"] == DBNull.Value ? 0 : Convert.ToInt32(reader["EmpRepManID"]);
                    }
                }

                result.CurrentEmployee = GetEmployee(conn, clientId, employeeId);
                if (result.CurrentEmployee == null) return result;
                result.CurrentEmployee.Relationship = "CurrentEmployee";

                if (reportingManagerId > 0)
                {
                    result.ReportingManager = GetEmployee(conn, clientId, reportingManagerId);
                    if (result.ReportingManager != null)
                    {
                        result.ReportingManager.Relationship = "ReportingManager";
                        result.ReportingManager.DirectReportCount = CountDirectReports(conn, clientId, reportingManagerId);
                    }
                }

                result.DirectReports = GetDirectReports(conn, clientId, employeeId);
                foreach (var employee in result.DirectReports)
                {
                    employee.Relationship = "DirectReport";
                    employee.DirectReportCount = CountDirectReports(conn, clientId, employee.EmpID);
                }

                result.CurrentEmployee.DirectReportCount = result.DirectReports.Count;
                result.Success = true;
                return result;
            }
            finally
            {
                if (conn != null) conn = _db.closeDBConnection();
            }
        }

        private static OrganisationChartEmployee GetEmployee(OleDbConnection conn, int clientId, int employeeId)
        {
            const string sql = @"SELECT E.EmpID, E.EmpCode, E.EmpName, E.EmpRepManID,
 D.DepartmentTitle, G.DesignationTitle
FROM (((ClientMas C INNER JOIN EmpMas E ON C.ClientID = E.ClientID)
 INNER JOIN DepMas D ON E.DepartmentID = D.DepartmentID)
 INNER JOIN DesigMas G ON E.EmpDesignationID = G.DesignationID)
WHERE C.ClientID = ? AND E.EmpID = ?
 AND C.IsActive = True AND C.IsDeleted = False
 AND E.IsActive = True AND E.IsDeleted = False AND E.ResignedStatus = False";
            using (OleDbCommand cmd = conn.CreateCommand())
            {
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = sql;
                cmd.Parameters.Add("?", OleDbType.Integer).Value = clientId;
                cmd.Parameters.Add("?", OleDbType.Integer).Value = employeeId;
                using (OleDbDataReader reader = cmd.ExecuteReader())
                {
                    if (reader == null || !reader.Read()) return null;
                    return ReadEmployee(reader);
                }
            }
        }

        private static List<OrganisationChartEmployee> GetDirectReports(OleDbConnection conn, int clientId, int managerId)
        {
            const string sql = @"SELECT E.EmpID, E.EmpCode, E.EmpName, E.EmpRepManID,
 D.DepartmentTitle, G.DesignationTitle
FROM (((ClientMas C INNER JOIN EmpMas E ON C.ClientID = E.ClientID)
 INNER JOIN DepMas D ON E.DepartmentID = D.DepartmentID)
 INNER JOIN DesigMas G ON E.EmpDesignationID = G.DesignationID)
WHERE C.ClientID = ? AND E.EmpRepManID = ?
 AND C.IsActive = True AND C.IsDeleted = False
 AND E.IsActive = True AND E.IsDeleted = False AND E.ResignedStatus = False
ORDER BY E.EmpName";
            var rows = new List<OrganisationChartEmployee>();
            using (OleDbCommand cmd = conn.CreateCommand())
            {
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = sql;
                cmd.Parameters.Add("?", OleDbType.Integer).Value = clientId;
                cmd.Parameters.Add("?", OleDbType.Integer).Value = managerId;
                using (OleDbDataReader reader = cmd.ExecuteReader())
                    while (reader != null && reader.Read()) rows.Add(ReadEmployee(reader));
            }
            return rows;
        }

        private static int CountDirectReports(OleDbConnection conn, int clientId, int managerId)
        {
            const string sql = @"SELECT COUNT(*) FROM EmpMas E INNER JOIN ClientMas C ON E.ClientID = C.ClientID
WHERE C.ClientID = ? AND E.EmpRepManID = ? AND C.IsActive = True AND C.IsDeleted = False
AND E.IsActive = True AND E.IsDeleted = False AND E.ResignedStatus = False";
            using (OleDbCommand cmd = conn.CreateCommand())
            {
                cmd.CommandType = CommandType.Text;
                cmd.CommandText = sql;
                cmd.Parameters.Add("?", OleDbType.Integer).Value = clientId;
                cmd.Parameters.Add("?", OleDbType.Integer).Value = managerId;
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        private static OrganisationChartEmployee ReadEmployee(OleDbDataReader reader)
        {
            return new OrganisationChartEmployee
            {
                EmpID = Convert.ToInt32(reader["EmpID"]),
                EmpCode = Convert.ToString(reader["EmpCode"]) ?? "",
                EmpName = Convert.ToString(reader["EmpName"]) ?? "",
                EmpRepManID = reader["EmpRepManID"] == DBNull.Value ? 0 : Convert.ToInt32(reader["EmpRepManID"]),
                DepartmentTitle = Convert.ToString(reader["DepartmentTitle"]) ?? "",
                DesignationTitle = Convert.ToString(reader["DesignationTitle"]) ?? ""
            };
        }
    }
}

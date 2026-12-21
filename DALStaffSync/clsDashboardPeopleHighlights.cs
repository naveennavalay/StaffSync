using ModelStaffSync;
using System;
using System.Collections.Generic;

namespace DALStaffSync
{
    public sealed class clsDashboardPeopleHighlights
    {
        private readonly dbStaffSync.clsDashboardPeopleHighlights _dal =
            new dbStaffSync.clsDashboardPeopleHighlights();

        public int GetClientIdForEmployee(int employeeId) => _dal.GetClientIdForEmployee(employeeId);
        public List<DashboardPeopleEmployee> GetEmployees(int clientId) => _dal.GetEmployees(clientId);
        public List<DashboardPeopleLeave> GetApprovedLeaveToday(int clientId, DateTime today) =>
            _dal.GetApprovedLeaveToday(clientId, today);
    }
}

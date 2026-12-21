using ModelStaffSync;

namespace DALStaffSync
{
    public sealed class clsOrganisationChart
    {
        private readonly dbStaffSync.clsOrganisationChart _dal = new dbStaffSync.clsOrganisationChart();
        public OrganisationChartResponse GetForEmployee(int employeeId)
        {
            return _dal.GetForEmployee(employeeId);
        }
    }
}

using System.Collections.Generic;

namespace ModelStaffSync
{
    public sealed class OrganisationChartEmployee
    {
        public int EmpID { get; set; }
        public string EmpCode { get; set; }
        public string EmpName { get; set; }
        public string DesignationTitle { get; set; }
        public string DepartmentTitle { get; set; }
        public int EmpRepManID { get; set; }
        public int DirectReportCount { get; set; }
        public string Relationship { get; set; }
    }

    public sealed class OrganisationChartResponse
    {
        public bool Success { get; set; }
        public OrganisationChartEmployee ReportingManager { get; set; }
        public OrganisationChartEmployee CurrentEmployee { get; set; }
        public List<OrganisationChartEmployee> DirectReports { get; set; }
            = new List<OrganisationChartEmployee>();
    }
}

using System;
namespace ModelStaffSync
{
    public sealed class DashboardPeopleEmployee
    {
        public int EmpID { get; set; }
        public string EmpCode { get; set; } = "";
        public string EmpName { get; set; } = "";
        public string DepartmentTitle { get; set; } = "";
        public string DesignationTitle { get; set; } = "";
        public DateTime? DOB { get; set; }
        public DateTime? DOJ { get; set; }
    }
    public sealed class DashboardPeopleLeave
    {
        public int EmpID { get; set; }
        public string EmpName { get; set; } = "";
        public string LeaveTypeTitle { get; set; } = "";
        public DateTime ActualLeaveDateFrom { get; set; }
        public DateTime ActualLeaveDateTo { get; set; }
    }
}

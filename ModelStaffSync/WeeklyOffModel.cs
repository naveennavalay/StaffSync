using System;
namespace ModelStaffSync
{
    public class WeeklyOffModel
    {
        public int WklyOffMasID { get; set; }
        public string WklyOffCode { get; set; }
        public string WklyOffTitle { get; set; }
        public DateTime WklyOffEffectiveDate { get; set; }
        public bool IsActive { get; set; }
        public bool IsDelete { get; set; }
        public string WklyOffDays { get; set; }
    }
    public class WeeklyOffCreateRequest { public string WklyOffTitle { get; set; } public DateTime WklyOffEffectiveDate { get; set; } public bool IsActive { get; set; } = true; }
    public class WeeklyOffUpdateRequest { public int WklyOffMasID { get; set; } public string WklyOffTitle { get; set; } public DateTime WklyOffEffectiveDate { get; set; } public bool IsActive { get; set; } }
    public class WeeklyOffStatusRequest { public int WklyOffMasID { get; set; } public bool IsActive { get; set; } }
    public class WeeklyOffIdRequest { public int WklyOffMasID { get; set; } }
}

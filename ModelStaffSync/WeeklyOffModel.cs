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

    public class WeeklyOffCreateRequest
    {
        public string WklyOffTitle { get; set; }
        public DateTime WklyOffEffectiveDate { get; set; }
        public bool IsActive { get; set; } = true;

        // WklyOffDay values: 1=Monday ... 7=Sunday.
        public int[] SelectedDays { get; set; }
    }

    public class WeeklyOffUpdateRequest
    {
        public int WklyOffMasID { get; set; }
        public string WklyOffTitle { get; set; }
        public DateTime WklyOffEffectiveDate { get; set; }
        public bool IsActive { get; set; }

        // WklyOffDay values: 1=Monday ... 7=Sunday.
        public int[] SelectedDays { get; set; }
    }

    public class WeeklyOffStatusRequest
    {
        public int WklyOffMasID { get; set; }
        public bool IsActive { get; set; }
    }

    public class WeeklyOffIdRequest
    {
        public int WklyOffMasID { get; set; }
    }
}

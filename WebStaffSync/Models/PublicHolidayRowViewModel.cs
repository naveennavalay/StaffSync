using System;

namespace WebStaffSync.Models
{
    public sealed class PublicHolidayRowViewModel
    {
        public string HolidayTitle { get; set; } = string.Empty;
        public DateTime HolidayDate { get; set; }
        public string DayName { get; set; } = string.Empty;
        public string HolidayType { get; set; } = string.Empty;
        public bool IsFestival { get; set; }
    }
}

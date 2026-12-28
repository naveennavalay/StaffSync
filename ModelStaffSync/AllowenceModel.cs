using System;
using System.ComponentModel;

namespace ModelStaffSync
{
    public class AllowenceModel
    {
        public int AllID { get; set; }
        [DisplayName("Earnings Code")]
        public string AllCode { get; set; }
        [DisplayName("Earnings Title")]
        public string AllTitle { get; set; }
        [DisplayName("Earnings Description")]
        public string AllDescription { get; set; }
        public bool IsFixed { get; set; }
        public bool IsActive { get; set; }
        public bool IsDeleted { get; set; }
        public bool VisibleInPayslip { get; set; }
        public bool ProrataBasis { get; set; }
        public int OrderID { get; set; }
        public string CalcFormula { get; set; }
        public decimal MaxCap { get; set; }
        public bool CompContribute { get; set; }
    }
}

namespace ModelStaffSync
{
    public class LastCompanyMasterModel
    {
        public int LastCompanyInfoID { get; set; }
        public string LastCompanyCode { get; set; } = "";
        public string LastCompanyTitle { get; set; } = "";
        public string LastCompanyAddress { get; set; } = "";
        public bool IsActive { get; set; }
        public bool IsDeleted { get; set; }
    }
}
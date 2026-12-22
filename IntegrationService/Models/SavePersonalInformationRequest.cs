using System;

namespace IntegrationService.Models
{
    public sealed class SavePersonalInformationRequest
    {
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; }
        public bool IsActive { get; set; }
        public int BloodGroupId { get; set; }
        public string DateOfBirth { get; set; }
        public int SexId { get; set; }
        public string ContactNumber1 { get; set; }
        public string Email { get; set; }
        public EmployeeAddressUpdate CurrentAddress { get; set; }
        public EmployeeAddressUpdate PermanentAddress { get; set; }
    }

    public sealed class EmployeeAddressUpdate
    {
        public string Address1 { get; set; }
        public string Address2 { get; set; }
        public string Area { get; set; }
        public string City { get; set; }
        public string Pin { get; set; }
        public string State { get; set; }
        public string Country { get; set; }
    }
}

using System;
using System.Globalization;
using System.Net;
using System.Web.Http;
using System.Linq;
using DALStaffSync;
using ModelStaffSync;

namespace IntegrationService.Controllers
{
    /// <summary>
    /// Saves only the editable fields shown in the WebStaffSync Professional Information popup.
    /// Reporting Manager selection is accepted as an employee ID and validated against the
    /// authenticated administrator's tenant before updating EmpMas.EmpRepManID. Photo remains read-only.
    /// </summary>
    [RoutePrefix("api/employee-professional-information")]
    public sealed class EmployeeProfessionalInformationController : ApiController
    {
        [HttpPost]
        [Route("save/{adminEmployeeId:int}")]
        public IHttpActionResult Save(int adminEmployeeId, [FromBody] ProfessionalInformationSaveRequest model)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The save request is not authorised." });

            if (adminEmployeeId <= 0 || model == null || model.EmployeeId <= 0)
                return BadRequest("A valid administrator and employee are required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0 || employeeDal.GetEmployeeClientID(model.EmployeeId) != clientId)
                    return NotFound();

                var employee = employeeDal.GetSelectedEmployeeInfo(model.EmployeeId);
                var personalDal = new clsEmployeePersonalInfo();
                var personal = personalDal.GetEmpPersonalPersonalInfo(model.EmployeeId);
                if (employee == null || personal == null || personal.EmpID != model.EmployeeId)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Employee personal information is not available for saving." });

                DateTime joiningDate, probationDate, confirmationDate, employmentEffectiveDate, shiftEffectiveDate;
                if (!TryDate(model.DateOfJoining, out joiningDate) ||
                    !TryDate(model.LastProbationDate, out probationDate) ||
                    !TryDate(model.ConfirmationDate, out confirmationDate) ||
                    !TryDate(model.EmploymentEffectiveFrom, out employmentEffectiveDate) ||
                    !TryDate(model.ShiftEffectiveFrom, out shiftEffectiveDate))
                    return BadRequest("Please enter valid dates in dd-MMM-yyyy format.");

                if (model.DepartmentId <= 0 || model.DesignationId <= 0 || model.BranchId <= 0 ||
                    model.EmploymentTypeId <= 0 || model.ShiftId <= 0 || model.ProfileCategoryId <= 0 ||
                    model.ContactRelationshipId <= 0 || model.NomineeRelationshipId <= 0)
                    return BadRequest("Please select valid values for all required dropdowns.");

                // Preserve the existing reporting manager unless the user selected another
                // active employee from the same tenant in the Reporting Manager picker.
                int reportingManagerId = employee.EmpRepManID;
                if (model.ReportingManagerId > 0)
                {
                    if (model.ReportingManagerId == model.EmployeeId ||
                        employeeDal.GetEmployeeClientID(model.ReportingManagerId) != clientId)
                        return BadRequest("Please select a different active employee from the same organisation as Reporting Manager.");
                    var managerInfo = employeeDal.GetSelectedEmployeeInfo(model.ReportingManagerId);
                    if (managerInfo == null || !managerInfo.IsActive)
                        return BadRequest("The selected Reporting Manager is not active or is no longer available.");
                    reportingManagerId = model.ReportingManagerId;
                }

                // Match the desktop frmEmployeeMaster Save workflow. Preserve all employee
                // fields outside this popup and update only the selected Reporting Manager ID.
                int employeeResult = employeeDal.UpdateEmployeeMaster(
                    model.EmployeeId, employee.EmpCode, employee.EmpName,
                    model.DesignationId, reportingManagerId, model.DepartmentId,
                    employee.BloodGroupID, employee.IsActive, false, clientId);
                if (employeeResult <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Employee department/designation could not be updated." });

                var contactDal = new clsEmpContactPersonMas();
                int contactId = personal.ContactID1;
                int contactResult = 0;
                if (contactId > 0)
                    contactResult = contactDal.UdpateContactInfo(contactId, (model.ContactName ?? "").Trim(),
                        (model.ContactNumber ?? "").Trim(), model.ContactRelationshipId, 1);
                else
                    contactResult = contactDal.InsertContactInfo((model.ContactName ?? "").Trim(),
                        (model.ContactNumber ?? "").Trim(), model.ContactRelationshipId, 1);
                if (contactResult <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Contact Personal Info could not be saved." });
                if (contactId <= 0) contactId = contactResult;

                var nomineeDal = new clsEmpNomineeMas();
                var existingNominee = nomineeDal.GetNomineeInfo(model.EmployeeId);
                int nomineeResult;
                if (existingNominee != null && existingNominee.NomineeID > 0)
                    nomineeResult = nomineeDal.UdpateNomineeInfo(existingNominee.NomineeID,
                        (model.NomineeName ?? "").Trim(), model.EmployeeId,
                        model.NomineeRelationshipId, (model.NomineeContactNumber ?? "").Trim());
                else
                    nomineeResult = nomineeDal.InsertNomineeIfo((model.NomineeName ?? "").Trim(),
                        model.EmployeeId, model.NomineeRelationshipId, (model.NomineeContactNumber ?? "").Trim());
                if (nomineeResult <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Nomination Details could not be saved." });

                // Keep all personal fields outside this popup unchanged. The DAL signature
                // names the address parameters PermanentAddressID then CurrentAddressID.
                int personalResult = personalDal.UpdateEmployeePersonalInfo(
                    model.EmployeeId, personal.DOB, joiningDate, probationDate, confirmationDate,
                    personal.EduQualID, personal.PerAddressID, personal.CurAddressID,
                    personal.ContactNumber1, personal.ContactNumber2,
                    contactId, personal.ContactID2, personal.SexID,
                    personal.LastCompanyInfoID, model.BranchId,
                    model.GoldProfile, model.ProfileCategoryId);
                if (personalResult <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Professional personal details could not be saved." });

                var shiftDal = new clsShiftMas();
                int shiftResult = shiftDal.UpdateEmployeeShiftInfo(1, model.EmployeeId, model.ShiftId, shiftEffectiveDate);
                if (shiftResult == 0)
                    shiftResult = shiftDal.InsertEmployeeShiftInfo(model.EmployeeId, model.ShiftId, shiftEffectiveDate);
                if (shiftResult <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Shift information could not be saved." });

                var employmentDal = new clsEmploymentTypeInfo();
                int employmentResult = employmentDal.UpdateEmploymentTypeInfo(1, model.EmployeeId, model.EmploymentTypeId, employmentEffectiveDate);
                if (employmentResult == 0)
                    employmentResult = employmentDal.InsertEmploymentTypeInfo(model.EmployeeId, model.EmploymentTypeId, employmentEffectiveDate);
                if (employmentResult <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Employment Type information could not be saved." });

                return Ok(new { success = true, message = "Professional information saved successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Professional Information save failed for employee {0}: {1}", model.EmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Professional information could not be saved. Please check the IntegrationService log for details." });
            }
        }

        private static bool TryDate(string value, out DateTime date)
        {
            return DateTime.TryParseExact(value, new[] { "dd-MMM-yyyy", "dd-MM-yyyy", "yyyy-MM-dd" },
                CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = System.Configuration.ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (string.IsNullOrWhiteSpace(configuredKey) || configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" || string.IsNullOrWhiteSpace(suppliedKey)) return false;
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] expected = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(configuredKey));
                byte[] actual = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(suppliedKey));
                int difference = expected.Length ^ actual.Length;
                for (int i = 0; i < expected.Length; i++) difference |= expected[i] ^ actual[i];
                return difference == 0;
            }
        }
    }

    public sealed class ProfessionalInformationSaveRequest
    {
        public int EmployeeId { get; set; }
        public int ReportingManagerId { get; set; }
        public string DateOfJoining { get; set; }
        public string LastProbationDate { get; set; }
        public string ConfirmationDate { get; set; }
        public int DepartmentId { get; set; }
        public bool GoldProfile { get; set; }
        public int ProfileCategoryId { get; set; }
        public int DesignationId { get; set; }
        public int EmploymentTypeId { get; set; }
        public string EmploymentEffectiveFrom { get; set; }
        public int BranchId { get; set; }
        public int ShiftId { get; set; }
        public string ShiftEffectiveFrom { get; set; }
        public string ContactName { get; set; }
        public int ContactRelationshipId { get; set; }
        public string ContactNumber { get; set; }
        public string NomineeName { get; set; }
        public int NomineeRelationshipId { get; set; }
        public string NomineeContactNumber { get; set; }
    }
}

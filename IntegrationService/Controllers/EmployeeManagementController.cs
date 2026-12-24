using DALStaffSync;
using IntegrationService.Models;
using System.Globalization;
using System;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/employee-management")]
    public sealed class EmployeeManagementController : ApiController
    {
        [HttpGet, Route("active-employees/{employeeId:int}")]
        public IHttpActionResult GetActiveEmployees(int employeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The employee list request is not authorised.");
            if (employeeId <= 0) return BadRequest("A valid employee identity is required.");
            try
            {
                var dal = new clsEmployeeMaster(); int clientId = dal.GetEmployeeClientID(employeeId);
                if (clientId <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "ClientID could not be resolved for the authenticated employee." });
                return Ok(new { success = true, items = dal.GetActiveEmployeesByClientID(clientId) ?? new System.Collections.Generic.List<ModelStaffSync.ReportingManagerInfo>() });
            }
            catch (Exception ex) { System.Diagnostics.Trace.TraceError("Active employee list failed for {0}: {1}", employeeId, ex); return Content(HttpStatusCode.InternalServerError, new { success = false, message = "The active employee list could not be retrieved." }); }
        }

        [HttpPost, Route("{operation}/{adminEmployeeId:int}/{targetEmployeeId:int}")]
        public IHttpActionResult ChangeEmployee(string operation, int adminEmployeeId, int targetEmployeeId)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The employee operation is not authorised.");
            if (adminEmployeeId <= 1 || targetEmployeeId <= 1 || adminEmployeeId == targetEmployeeId) return BadRequest("A valid different employee must be selected.");
            try
            {
                var dal = new clsEmployeeMaster(); int clientId = dal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0 || dal.GetEmployeeClientID(targetEmployeeId) != clientId) return NotFound();
                int affected;
                if (string.Equals(operation, "disable", StringComparison.OrdinalIgnoreCase)) affected = dal.SetEmployeeActiveStatusForClient(targetEmployeeId, clientId, false);
                else if (string.Equals(operation, "delete", StringComparison.OrdinalIgnoreCase)) affected = dal.DeleteEmployeeForClient(targetEmployeeId, clientId);
                else return BadRequest("Unsupported employee operation.");
                if (affected <= 0) return Content(HttpStatusCode.Conflict, new { success = false, message = "No employee record was changed. It may already be disabled/deleted or may not belong to this organisation." });
                return Ok(new { success = true, message = operation.Equals("disable", StringComparison.OrdinalIgnoreCase) ? "Employee disabled successfully." : "Employee deleted successfully." });
            }
            catch (Exception ex) { System.Diagnostics.Trace.TraceError("Employee {0} failed for {1}: {2}", operation, targetEmployeeId, ex); return Content(HttpStatusCode.Conflict, new { success = false, message = operation.Equals("delete", StringComparison.OrdinalIgnoreCase) ? "The employee could not be deleted. Related records or database relationships may prevent permanent deletion." : "The employee could not be disabled." }); }
        }

        [HttpPost, Route("personal-information/{adminEmployeeId:int}")]
        public IHttpActionResult SavePersonalInformation(int adminEmployeeId, SavePersonalInformationRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The employee information request is not authorised.");
            if (adminEmployeeId <= 1 || input == null || input.EmployeeId <= 1)
                return BadRequest("A valid administrator and employee are required.");
            if (string.IsNullOrWhiteSpace(input.EmployeeName) || input.BloodGroupId <= 0 || input.SexId <= 0)
                return BadRequest("Employee Name, Blood Group and Gender are required.");
            if (!DateTime.TryParseExact(input.DateOfBirth,
                    new[] { "dd-MMM-yyyy", "dd-MM-yyyy", "yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ss.fffZ" },
                    CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeLocal, out DateTime dob))
                return BadRequest("Enter a valid Date Of Birth in dd-MMM-yyyy format.");
            if (input.CurrentAddress == null || input.PermanentAddress == null ||
                string.IsNullOrWhiteSpace(input.CurrentAddress.State) || string.IsNullOrWhiteSpace(input.CurrentAddress.Country) ||
                string.IsNullOrWhiteSpace(input.PermanentAddress.State) || string.IsNullOrWhiteSpace(input.PermanentAddress.Country))
                return BadRequest("Valid State and Country values are required for both addresses.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0 || employeeDal.GetEmployeeClientID(input.EmployeeId) != clientId)
                    return NotFound();

                var employee = employeeDal.GetSelectedEmployeeInfo(input.EmployeeId);
                var personalDal = new clsEmployeePersonalInfo();
                var personal = personalDal.GetEmpPersonalPersonalInfo(input.EmployeeId);
                if (employee == null || employee.EmpID != input.EmployeeId)
                    return NotFound();
                if (personal == null || personal.EmpID != input.EmployeeId ||
                    personal.PersonalInfoID <= 0 || personal.CurAddressID <= 0 || personal.PerAddressID <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "The employee's existing Personal Information or address records could not be resolved. No changes were saved." });

                var addressDal = new clsAddressInfo();
                int currentAddressId = addressDal.UpdateAddressInfo(personal.CurAddressID,
                    input.CurrentAddress.Address1 ?? "", input.CurrentAddress.Address2 ?? "",
                    input.CurrentAddress.Area ?? "", input.CurrentAddress.City ?? "",
                    input.CurrentAddress.Pin ?? "", input.CurrentAddress.State, input.CurrentAddress.Country);
                if (currentAddressId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Current Address could not be updated. Please verify the selected State and Country." });

                int permanentAddressId = addressDal.UpdateAddressInfo(personal.PerAddressID,
                    input.PermanentAddress.Address1 ?? "", input.PermanentAddress.Address2 ?? "",
                    input.PermanentAddress.Area ?? "", input.PermanentAddress.City ?? "",
                    input.PermanentAddress.Pin ?? "", input.PermanentAddress.State, input.PermanentAddress.Country);
                if (permanentAddressId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Permanent Address could not be updated. Please verify the selected State and Country." });

                int employeeResult = employeeDal.UpdateEmployeeMaster(
                    employee.EmpID, employee.EmpCode, input.EmployeeName.Trim(),
                    employee.EmpDesignationID, employee.EmpRepManID, employee.DepartmentID,
                    input.BloodGroupId, input.IsActive, false, clientId);
                if (employeeResult <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Employee master information could not be updated." });

                // The database method assigns parameter 7 to PerAddressID and
                // parameter 8 to CurAddressID. Keep this order explicit.
                int personalResult = personalDal.UpdateEmployeePersonalInfo(
                    input.EmployeeId, dob, personal.DOJ, personal.LastDateOfProbation,
                    personal.DateOfConfirmation, personal.EduQualID,
                    permanentAddressId, currentAddressId,
                    input.ContactNumber1 ?? "", input.Email ?? "",
                    personal.ContactID1, personal.ContactID2, input.SexId,
                    personal.LastCompanyInfoID, personal.ClientBranchID,
                    personal.GoldProfile, personal.ProfileCategoryMasID);
                if (personalResult <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Personal Information could not be updated. Please verify the employee's existing personal record." });

                return Ok(new { success = true, message = "Personal information saved successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Personal information save failed for employee {0}: {1}", input.EmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Personal information could not be saved. Please try again or contact your administrator." });
            }
        }


        public sealed class SaveFamilyMemberRequest
        {
            public int EmployeeId { get; set; }
            public int PersonalInfoId { get; set; }
            public int EmpPerFamInfoId { get; set; }
            public string FamMemName { get; set; }
            public string FamMemDOB { get; set; }
            public int FamMemAge { get; set; }
            public string FamMemRelationship { get; set; }
            public string FamMemAddr1 { get; set; }
            public string FamMemAddr2 { get; set; }
            public string FamMemArea { get; set; }
            public string FamMemCity { get; set; }
            public string FamMemState { get; set; }
            public string FamMemPIN { get; set; }
            public string FamMemCountry { get; set; }
            public string FamMemContactNumber { get; set; }
            public string FamMemMailID { get; set; }
            public string FamMemBloodGroup { get; set; }
            public bool FamMemInsuranceEnrolled { get; set; }

            // Contact Person and Nominee remain UI/name-match indicators for now.
            // They are intentionally not sent to the current DAL because the
            // existing EmpFamilyInfo schema has no corresponding columns.
        }

        [HttpPost, Route("family-member/{adminEmployeeId:int}")]
        public IHttpActionResult SaveFamilyMember(int adminEmployeeId, SaveFamilyMemberRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The family member request is not authorised.");

            if (adminEmployeeId <= 1 || input == null ||
                input.EmployeeId <= 1 || input.PersonalInfoId <= 0)
                return BadRequest("A valid administrator, employee and personal information record are required.");

            if (String.IsNullOrWhiteSpace(input.FamMemName) ||
                String.IsNullOrWhiteSpace(input.FamMemRelationship))
                return BadRequest("Member Name and Relationship are mandatory.");

            if (!DateTime.TryParseExact(input.FamMemDOB,
                    new[] { "yyyy-MM-dd", "dd-MMM-yyyy", "dd-MM-yyyy" },
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces,
                    out DateTime dateOfBirth))
                return BadRequest("Enter a valid Date Of Birth.");

            if (input.FamMemAge < 0)
                return BadRequest("Age cannot be negative.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                int adminClientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                if (adminClientId <= 0 ||
                    employeeDal.GetEmployeeClientID(input.EmployeeId) != adminClientId)
                    return NotFound();

                var personalDal = new clsEmployeePersonalInfo();
                var personal = personalDal.GetEmpPersonalPersonalInfo(input.EmployeeId);
                if (personal == null || personal.PersonalInfoID != input.PersonalInfoId ||
                    personal.EmpID != input.EmployeeId)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "The employee Personal Information record could not be validated."
                    });

                var familyDal = new clsEmpPersonalFamilyMemberInfo();

                if (input.EmpPerFamInfoId > 0)
                {
                    var existing = familyDal.GetEmpPersonalFamilyMemberInfo(input.PersonalInfoId);
                    if (existing == null || !existing.Any(x => x.EmpPerFamInfoID == input.EmpPerFamInfoId))
                        return NotFound();
                }

                int savedId;
                if (input.EmpPerFamInfoId > 0)
                {
                    // Match the existing desktop frmEmployeeMaster Insert/Update
                    // DAL call signature; do not alter the existing database schema.
                    savedId = familyDal.UpdateEmployeePersonalFamilyMemberInfo(
                        input.EmpPerFamInfoId, input.PersonalInfoId,
                        input.FamMemName.Trim(), dateOfBirth, input.FamMemAge,
                        input.FamMemRelationship.Trim(),
                        input.FamMemAddr1 ?? "", input.FamMemAddr2 ?? "",
                        input.FamMemArea ?? "", input.FamMemCity ?? "",
                        input.FamMemState ?? "", input.FamMemPIN ?? "",
                        input.FamMemCountry ?? "", input.FamMemContactNumber ?? "",
                        input.FamMemMailID ?? "", input.FamMemBloodGroup ?? "",
                        input.FamMemInsuranceEnrolled);
                }
                else
                {
                    savedId = familyDal.InsertEmployeePersonalFamilyMemberInfo(
                        0, input.PersonalInfoId,
                        input.FamMemName.Trim(), dateOfBirth, input.FamMemAge,
                        input.FamMemRelationship.Trim(),
                        input.FamMemAddr1 ?? "", input.FamMemAddr2 ?? "",
                        input.FamMemArea ?? "", input.FamMemCity ?? "",
                        input.FamMemState ?? "", input.FamMemPIN ?? "",
                        input.FamMemCountry ?? "", input.FamMemContactNumber ?? "",
                        input.FamMemMailID ?? "", input.FamMemBloodGroup ?? "",
                        input.FamMemInsuranceEnrolled);
                }

                if (savedId <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "Family member information could not be written to the database."
                    });

                return Ok(new
                {
                    success = true,
                    empPerFamInfoId = savedId,
                    message = "Family member information saved successfully."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Family member save failed for employee {0}, family record {1}: {2}",
                    input.EmployeeId, input.EmpPerFamInfoId, ex);
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Family member information could not be saved. Please try again or contact your administrator."
                });
            }
        }

        public sealed class CreateEmployeeRequest
        {
            public string EmployeeName { get; set; }
            public string Email { get; set; }
            public int DesignationId { get; set; }
            public int DepartmentId { get; set; }
            public int ReportingManagerId { get; set; }
        }

        [HttpPost, Route("create/{adminEmployeeId:int}")]
        public IHttpActionResult CreateEmployee(int adminEmployeeId, CreateEmployeeRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return UnauthorizedResult("The employee creation request is not authorised.");

            if (adminEmployeeId <= 1 || input == null)
                return BadRequest("A valid administrator and employee details are required.");

            if (String.IsNullOrWhiteSpace(input.EmployeeName))
                return BadRequest("Employee Name is mandatory.");

            if (String.IsNullOrWhiteSpace(input.Email))
                return BadRequest("Mail ID is mandatory.");

            System.Net.Mail.MailAddress parsedEmail;
            try { parsedEmail = new System.Net.Mail.MailAddress(input.Email.Trim()); }
            catch { return BadRequest("Please enter a valid Mail ID."); }

            if (!String.Equals(parsedEmail.Address, input.Email.Trim(), StringComparison.OrdinalIgnoreCase))
                return BadRequest("Please enter a valid Mail ID.");

            if (input.DesignationId <= 0 || input.DepartmentId <= 0)
                return BadRequest("Designation and Department are mandatory.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(adminEmployeeId);

                if (clientId <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "Client information could not be resolved."
                    });

                if (input.ReportingManagerId > 0 &&
                    employeeDal.GetEmployeeClientID(input.ReportingManagerId) != clientId)
                    return BadRequest("The selected Reporting Manager is not valid for this organisation.");

                // Match frmEmployeeMaster.btnGenerateDetails_Click exactly.
                var genFunc = new clsGenFunc();
                var employeeSequence = genFunc.getMaxRowCount("EMPMas", "EmpCode", clientId);

                if (employeeSequence == null || employeeSequence.Data <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "Employee Code could not be generated."
                    });

                int generatedEmployeeId = employeeSequence.Data;
                string employeeCode = "EMP-" + generatedEmployeeId.ToString().PadLeft(4, '0');

                // 1. Employee Master.
                int employeeId = employeeDal.InsertEmployeeMaster(
                    generatedEmployeeId,
                    employeeCode,
                    input.EmployeeName.Trim(),
                    input.DesignationId,
                    input.ReportingManagerId > 0 ? input.ReportingManagerId : 1,
                    input.DepartmentId,
                    1,
                    true,
                    false,
                    clientId);

                if (employeeId <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "Employee Master record could not be created."
                    });

                // The desktop address DAL stores StateID/CountryID by resolving
                // the supplied State/Country titles. Use lookup ID 1 as defaults.
                var stateDal = new clsStates();
                var countryDal = new clsCountries();
                string defaultState = stateDal.GetStateByID(1);
                string defaultCountry = countryDal.GetCountryByID(1);

                if (String.IsNullOrWhiteSpace(defaultState) ||
                    String.IsNullOrWhiteSpace(defaultCountry))
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        employeeId,
                        message = "Default State/Country lookup ID 1 could not be resolved."
                    });

                var addressDal = new clsAddressInfo();

                // 2. Current Address (blank address fields).
                int currentAddressId = addressDal.InsertAddressInfo(
                    "", "", "", "", "", defaultState, defaultCountry);

                if (currentAddressId <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        employeeId,
                        message = "Default Current Address record could not be created."
                    });

                // 3. Permanent Address (blank address fields).
                int permanentAddressId = addressDal.InsertAddressInfo(
                    "", "", "", "", "", defaultState, defaultCountry);

                if (permanentAddressId <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        employeeId,
                        currentAddressId,
                        message = "Default Permanent Address record could not be created."
                    });

                var contactPersonDal = new clsEmpContactPersonMas();
                int contactInfoId = contactPersonDal.InsertContactInfo("", "", 1, 1);

                // 4. Personal Information. Preserve the exact desktop DAL
                // argument order: Permanent Address precedes Current Address.
                var personalDal = new clsEmployeePersonalInfo();
                DateTime today = DateTime.Today;

                int personalInfoId = personalDal.InsertEmployeePersonalInfo(
                    employeeId,
                    today,
                    today,
                    today,
                    today,
                    1,
                    permanentAddressId,
                    currentAddressId,
                    "",
                    input.Email.Trim(),
                    contactInfoId,
                    contactInfoId,
                    1,
                    1,
                    1,
                    false,
                    1);

                if (personalInfoId <= 0)
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        employeeId,
                        currentAddressId,
                        permanentAddressId,
                        message = "Personal Information record could not be created."
                    });

                return Ok(new
                {
                    success = true,
                    employeeId,
                    employeeCode,
                    personalInfoId,
                    currentAddressId,
                    permanentAddressId,
                    message = "Employee created successfully."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "New employee creation failed for administrator {0}: {1}",
                    adminEmployeeId, ex);

                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Employee creation could not be completed. Please contact your administrator."
                });
            }
        }

        private IHttpActionResult UnauthorizedResult(string message) => ResponseMessage(Request.CreateResponse(HttpStatusCode.Unauthorized, new { success = false, message }));
        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key") ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (string.IsNullOrWhiteSpace(configuredKey) || configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" || string.IsNullOrWhiteSpace(suppliedKey)) return false;
            using (var sha = SHA256.Create()) { byte[] a = sha.ComputeHash(Encoding.UTF8.GetBytes(configuredKey)); byte[] b = sha.ComputeHash(Encoding.UTF8.GetBytes(suppliedKey)); int diff = a.Length ^ b.Length; for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i]; return diff == 0; }
        }
    }
}

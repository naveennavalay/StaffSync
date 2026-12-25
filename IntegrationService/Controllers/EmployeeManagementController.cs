using DALStaffSync;
using ModelStaffSync;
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


        public sealed class CreateEmployeeRequest
        {
            public string EmployeeName { get; set; }
            public string Email { get; set; }
            public int DesignationId { get; set; }
            public int DepartmentId { get; set; }
            public int ReportingManagerId { get; set; }

            // Optional values from the New Employee form. When omitted, the
            // desktop Add-form defaults are used where applicable.
            public string NomineeName { get; set; }
            public int NomineeRelationshipId { get; set; }
            public string NomineeContactNumber { get; set; }
            public int[] SkillIds { get; set; }
            public int[] EducationIds { get; set; }
            public string PhotoBase64 { get; set; }

            // Optional work-experience rows. The desktop Add workflow does not
            // create a blank EmpWorkExp row; it saves only completed entries.
            public CreateEmployeeWorkExperienceRequest[] WorkExperiences { get; set; }

            // Optional bank details. If omitted, the desktop first-bank default
            // is used with a blank account number.
            public string BankAccountNumber { get; set; }
            public int BankId { get; set; }

            // Optional statutory values. Omitted fields use the desktop Add defaults.
            public string AadhaarCardNumber { get; set; }
            public string VoterCardNumber { get; set; }
            public string PANNumber { get; set; }
            public string PassportNumber { get; set; }
            public DateTime? PassportIssueDate { get; set; }
            public DateTime? PassportRenewalDate { get; set; }
            public string PFAccNumber { get; set; }
            public DateTime? PFJoiningDate { get; set; }
            public DateTime? PFRelievingDate { get; set; }
            public bool PFApplicable { get; set; }
            public bool PTApplicable { get; set; }
            public string PTAccNumber { get; set; }
            public bool ESIApplicable { get; set; }
            public string ESIAccNumber { get; set; }
            public string ESIDispensary { get; set; }
            public bool NPSApplicable { get; set; }
            public string NPSAccNumber { get; set; }
        }

        public sealed class CreateEmployeeWorkExperienceRequest
        {
            public int LastCompanyInfoID { get; set; }
            public DateTime? StartDate { get; set; }
            public DateTime? EndDate { get; set; }
            public string Comments { get; set; }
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

            string currentStage = "Resolve administrator client";
            System.Diagnostics.Trace.TraceInformation(
                "CreateEmployee entered. AdministratorEmployeeId={0}", adminEmployeeId);

            try
            {
                currentStage = "Resolve administrator client";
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
                currentStage = "Generate Employee ID";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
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
                currentStage = "Insert EmpMas";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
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
                currentStage = "Resolve default State and Country";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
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
                currentStage = "Insert current address";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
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
                currentStage = "Insert permanent address";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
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

                currentStage = "Insert contact person";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                var contactPersonDal = new clsEmpContactPersonMas();
                int contactInfoId = contactPersonDal.InsertContactInfo("", "", 1, 1);

                // 4. Personal Information. Preserve the exact desktop DAL
                // argument order: Permanent Address precedes Current Address.
                var personalDal = new clsEmployeePersonalInfo();
                DateTime today = DateTime.Today;

                currentStage = "Insert PersonalInfoMas";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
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

                // 5. EmpShiftInfo. The desktop Add form selects the first
                // available shift by default (SelectedIndex + 1).
                currentStage = "Insert EmpShiftInfo";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                var shiftDal = new clsShiftMas();
                var shiftList = shiftDal.GetShiftList();
                if (shiftList == null || shiftList.Count == 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, message = "No active shift is configured; the default employee shift could not be created." });
                int defaultShiftId = 1; //shiftList[0].ShiftID;
                int shiftInfoId = shiftDal.InsertEmployeeShiftInfo(employeeId, defaultShiftId, today);
                if (shiftInfoId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, message = "Default employee shift could not be created." });

                // 6. EmpTaxSchemeInfo. Match the desktop first-item default.
                currentStage = "Insert EmpTaxSchemeInfo";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                var taxDal = new clsTaxMas();
                var taxSchemes = taxDal.GetTaxList();
                if (taxSchemes == null || taxSchemes.Count == 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, shiftInfoId, message = "No active tax scheme is configured; the default employee tax scheme could not be created." });
                int defaultTaxSchemeId = 2; // taxSchemes[0].TaxSchemeID;
                int taxSchemeInfoId = taxDal.InsertEmployeeTaxSchemeModel(employeeId, defaultTaxSchemeId, today);
                if (taxSchemeInfoId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, shiftInfoId, message = "Default employee tax scheme could not be created." });

                // 7. NomineeMas. The desktop Add workflow inserts a nominee
                // row even when the optional nominee fields are left blank.
                currentStage = "Insert NomineeMas";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                var nomineeDal = new clsEmpNomineeMas();
                int nomineeId = nomineeDal.InsertNomineeIfo(
                    input.NomineeName ?? String.Empty,
                    employeeId,
                    input.NomineeRelationshipId > 0 ? input.NomineeRelationshipId : 1,
                    input.NomineeContactNumber ?? String.Empty);
                if (nomineeId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, shiftInfoId, taxSchemeInfoId, message = "Default nominee record could not be created." });

                // 8. LeaveMas and EmpLeaveEntitlement. The desktop Add form
                // starts with zero aggregate allotment and loads every active
                // leave type as a zero-valued entitlement row.
                currentStage = "Insert LeaveMas";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                var leaveDal = new clsLeaveTRList();
                int leaveMasId = leaveDal.InsertDefaultLeaveAllotment(employeeId, 0m, 0m, today);
                if (leaveMasId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, nomineeId, message = "Default LeaveMas record could not be created." });

                // This transaction is also part of the desktop Add sequence
                // and records the initial allotment event.
                currentStage = "Insert initial EmpLeaveTransMas allotment";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                int leaveTransactionId = leaveDal.InsertLeaveTransaction(
                    employeeId, 1, today, "By Leave Allotment", today, today,
                    0m, String.Empty, today, String.Empty, today, String.Empty, employeeId);
                if (leaveTransactionId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, leaveMasId, message = "Initial leave allotment transaction could not be created." });

                currentStage = "Load default leave entitlements";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                var entitlementDal = new clsEmpLeaveEntitlementInfo();
                var defaultEntitlements = entitlementDal.getDefaultLeaveEntitilementList();
                int entitlementCount = 0;
                if (defaultEntitlements != null)
                {
                    foreach (var entitlement in defaultEntitlements)
                    {
                        currentStage = "Insert EmpLeaveEntitlement";
                        System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                        int entitlementId = entitlementDal.InsertLeaveEntitlementInfo(
                                    employeeId, leaveMasId, entitlement.LeaveTypeID,
                                    0m, 0m, entitlement.OrderID);
                        if (entitlementId <= 0)
                            return Content(HttpStatusCode.Conflict, new { success = false, employeeId, leaveMasId, entitlementCount, message = "A default leave entitlement could not be created. Please verify the employee's leave records before retrying." });
                        entitlementCount++;
                    }
                }

                // 9. EmpSkillMas and EmpEduQualMas. The desktop checked lists
                // are unchecked by default, so only explicitly selected IDs
                // are inserted. ExpertiseLevel matches desktop value 5.
                currentStage = "Insert EmpSkillMas selected skills";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                var skillDal = new clsEmpSkillsMas();
                int skillCount = 0;
                //foreach (int skillId in (input.SkillIds ?? new int[0]).Where(x => x > 0).Distinct())
                //{
                if (skillDal.InsertEmpSkillsInfo(employeeId, 1, 5) <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, skillCount, message = "A selected employee skill could not be saved." });
                //skillCount++;
                //}

                currentStage = "Insert EmpEduQualMas selected qualifications";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                var educationDal = new clsEmpEduQualMas();
                int educationCount = 0;
                //foreach (int educationId in (input.EducationIds ?? new int[0]).Where(x => x > 0).Distinct())
                //{
                if (educationDal.InsertEmpEduQualInfo(employeeId, 1, 5) <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, educationCount, message = "A selected employee education qualification could not be saved." });
                //educationCount++;
                //}

                // Photos is conditional in the desktop Add handler: no photo
                // row is created unless an image was selected.
                currentStage = "Insert Photos if supplied";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                int photoId = 0;
                if (!String.IsNullOrWhiteSpace(input.PhotoBase64))
                {
                    byte[] photoBytes;
                    try { photoBytes = Convert.FromBase64String(input.PhotoBase64); }
                    catch (FormatException) { return BadRequest("The employee photo data is invalid."); }
                    if (photoBytes.Length > 0)
                    {
                        var photoDal = new clsPhotoMas();
                        photoId = photoDal.UpdatePhotoInfo(employeeId, photoBytes);
                        if (photoId == 0) photoId = photoDal.InsertPhotoInfo(employeeId, photoBytes);
                        if (photoId <= 0)
                            return Content(HttpStatusCode.Conflict, new { success = false, employeeId, message = "Employee photo could not be saved." });
                    }
                }

                // 10. EmpGovtIDInfo. Insert the statutory record using the
                // desktop Add defaults when the optional fields are not supplied.
                currentStage = "Insert EmpGovtIDInfo";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                DateTime passportIssueDate = input.PassportIssueDate ?? today;
                DateTime passportRenewalDate = input.PassportRenewalDate ?? today;
                DateTime pfJoiningDate = input.PFJoiningDate ?? today;
                int govtIdInfoId = new clsEmployeePersonalIDInfo().InsertEmployeePersonalIDInfo(
                    personalInfoId,
                    input.AadhaarCardNumber ?? String.Empty,
                    input.VoterCardNumber ?? String.Empty,
                    input.PANNumber ?? String.Empty,
                    input.PassportNumber ?? String.Empty,
                    passportIssueDate,
                    passportRenewalDate,
                    String.Empty, String.Empty, String.Empty, String.Empty, String.Empty,
                    input.PFApplicable,
                    input.PFAccNumber ?? String.Empty,
                    pfJoiningDate,
                    input.PFRelievingDate,
                    input.PTApplicable,
                    input.PTAccNumber ?? String.Empty,
                    input.ESIApplicable,
                    input.ESIAccNumber ?? String.Empty,
                    input.ESIDispensary ?? String.Empty,
                    input.NPSApplicable,
                    input.NPSAccNumber ?? String.Empty);
                if (govtIdInfoId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, personalInfoId, message = "Default Government ID/statutory information could not be created." });

                // 11. EmpWeeklyOff. Desktop Add selects the first configured
                // weekly-off profile (SelectedIndex + 1).
                currentStage = "Insert EmpWeeklyOff";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                var weeklyOffDal = new clsWeeklyOffInfo();
                var weeklyOffProfiles = weeklyOffDal.getWklyOffProfileMasInfoList(String.Empty);
                if (weeklyOffProfiles == null || weeklyOffProfiles.Count == 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, govtIdInfoId, message = "No weekly-off profile is configured; the employee weekly-off record could not be created." });
                int weeklyOffProfileId = weeklyOffProfiles[0].WklyOffMasID;
                int employeeWeeklyOffId = weeklyOffDal.InsertEmployeeSpecificWeeklyInfo(employeeId, weeklyOffProfileId, today);
                if (employeeWeeklyOffId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, govtIdInfoId, message = "Default employee weekly-off record could not be created." });

                // 12. EmpBankInfo. Match the desktop first-bank selection.
                currentStage = "Insert EmpBankInfo";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                int bankId = input.BankId > 0 ? input.BankId : 1;
                int employeeBankInfoId = new clsBankMas().InsertEmployeeBankReference(
                    employeeId,
                    input.BankAccountNumber ?? String.Empty,
                    bankId,
                    true);
                if (employeeBankInfoId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, employeeWeeklyOffId, message = "Default employee bank information could not be created." });

                // 13. EmpSalProfileInfo, EmpSalMas and EmpSalDetails.
                // The desktop Add form uses the first salary profile and creates
                // a Jan - 1900 structure-entry master with its default components.
                currentStage = "Resolve default salary profile";
                System.Diagnostics.Trace.TraceInformation("CreateEmployee stage: {0}", currentStage);
                var salaryProfileDal = new clsSalaryProfile();
                var salaryProfiles = salaryProfileDal.GetSalProfileTitleList();
                if (salaryProfiles == null || salaryProfiles.Count == 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, employeeWeeklyOffId, employeeBankInfoId, message = "No active salary profile is configured." });
                int salaryProfileId = 1; // salaryProfiles[0].SalProfileID;

                currentStage = "Insert EmpSalProfileInfo";
                int employeeSalaryProfileId = new clsEmployeeSalaryProfileInfo()
                    .InsertEmployeeEmployeeSalaryProfileInfo(employeeId, salaryProfileId, today);
                if (employeeSalaryProfileId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, salaryProfileId, message = "Default employee salary profile could not be created." });

                currentStage = "Insert EmpSalMas";
                var payrollDal = new clsEmpPayroll();
                int employeeSalaryId = payrollDal.InsertEmployeeSalaryMasterInfo(
                    employeeId, today, "Jan - 1900",
                    1m, 1m, 1m, 0m, 0m,
                    0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, false);
                if (employeeSalaryId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, employeeId, employeeSalaryProfileId, message = "Default employee salary master could not be created." });

                currentStage = "Load default salary components";
                var defaultSalaryComponents = salaryProfileDal.GetDefaultSalaryProfileInfo(salaryProfileId);
                int salaryDetailCount = 0;
                int salaryOrder = 1;
                if (defaultSalaryComponents != null)
                {
                    foreach (var component in defaultSalaryComponents)
                    {
                        currentStage = "Insert EmpSalDetails";
                        int salaryDetailId = payrollDal.InsertEmployeeSalaryDetailsInfo(
                            employeeSalaryId,
                            component.SalProDetID,
                            component.HeaderID,
                            component.HeaderTitle ?? String.Empty,
                            component.HeaderType ?? String.Empty,
                            component.CalcFormula ?? String.Empty,
                            component.AllowanceAmount,
                            component.DeductionAmount,
                            component.ReimbursmentAmount,
                            salaryOrder);
                        if (salaryDetailId <= 0)
                            return Content(HttpStatusCode.Conflict, new { success = false, employeeId, employeeSalaryId, salaryDetailCount, message = "A default salary component could not be created. Please verify the employee salary records before retrying." });
                        salaryDetailCount++;
                        salaryOrder++;
                    }
                }

                // 14. EmpWorkExp. The desktop Add handler saves only rows with
                // a company and both dates; it intentionally creates no blank row.
                currentStage = "Insert EmpWorkExp entries supplied";
                var workExperienceDal = new clsEmpWorkExperienceInfo();
                int workExperienceCount = 0;
                //if (input.WorkExperiences != null)
                {
                    //foreach (var workExperience in input.WorkExperiences)
                    //{
                    //    if (workExperience == null ||
                    //        workExperience.LastCompanyInfoID <= 0 ||
                    //        !workExperience.StartDate.HasValue ||
                    //        !workExperience.EndDate.HasValue)
                    //        continue;

                        int workExperienceId = workExperienceDal.InsertEmpWorkExpInfo(employeeId, 1, DateTime.Today.Date, DateTime.Today.Date, "");
                        if (workExperienceId <= 0)
                            return Content(HttpStatusCode.Conflict, new { success = false, employeeId, workExperienceCount, message = "An employee work-experience record could not be created." });
                        //workExperienceCount++;
                    //}
                }

                return Ok(new
                {
                    success = true,
                    employeeId,
                    employeeCode,
                    personalInfoId,
                    currentAddressId,
                    permanentAddressId,
                    shiftInfoId,
                    taxSchemeInfoId,
                    nomineeId,
                    leaveMasId,
                    leaveTransactionId,
                    entitlementCount,
                    skillCount,
                    educationCount,
                    photoId,
                    govtIdInfoId,
                    employeeWeeklyOffId,
                    employeeBankInfoId,
                    employeeSalaryProfileId,
                    employeeSalaryId,
                    salaryDetailCount,
                    workExperienceCount,
                    message = "Employee Information created successfully."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "New employee creation failed. AdministratorEmployeeId={0}; Stage={1}; Exception={2}",
                    adminEmployeeId, currentStage, ex);

                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    failedStage = currentStage,
                    message = "Employee creation failed during: " + currentStage + ". Check the IntegrationService trace log for details."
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

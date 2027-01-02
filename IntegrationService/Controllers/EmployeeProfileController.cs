
using System;
using System.Configuration;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;
using DALStaffSync;
using IntegrationService.Infrastructure;
using ModelStaffSync;

namespace IntegrationService.Controllers
{
    /// <summary>
    /// Read-only employee profile API for WebStaffSync.
    /// All database operations are performed through DALStaffSync.
    /// </summary>
    [RoutePrefix("api/employee-profile")]
    public class EmployeeProfileController : ApiController
    {
        [HttpGet]
        [Route("{employeeId:int}")]
        public IHttpActionResult GetEmployeeProfile(int employeeId)
        {
            if (employeeId <= 0)
                return BadRequest("A valid employee identity is required.");

            if (!IsTrustedWebStaffSyncRequest())
            {
                return ResponseMessage(Request.CreateResponse(
                    HttpStatusCode.Unauthorized,
                    new
                    {
                        success = false,
                        message = "The profile request is not authorised."
                    }));
            }

            try
            {
                // Generate grid metadata from the ModelStaffSync class.
                // GridColumnAttribute settings are read by the metadata provider.
                var salaryComponentsGridColumns =
                    GridColumnMetadataProvider.GetColumns(typeof(SalaryProfileInfo));
                var familyMembersGridColumns =
                    GridColumnMetadataProvider.GetColumns(typeof(EmpPersonalFamilyMemberInfo));
                var documentsGridColumns =
                    GridColumnMetadataProvider.GetColumns(typeof(EmployeeDocumentInfo));

                // Diagnostic logging to verify the attribute values.
                Trace.TraceInformation(
                    "Salary profile grid metadata generated. Column count: {0}",
                    salaryComponentsGridColumns == null
                        ? 0
                        : salaryComponentsGridColumns.Count);

                if (salaryComponentsGridColumns != null)
                {
                    foreach (var column in salaryComponentsGridColumns)
                    {
                        Trace.TraceInformation(
                            "Salary grid column: {0}; Visible: {1}; Width: {2}; Alignment: {3}",
                            column.Field,
                            column.Visible,
                            column.Width,
                            column.Alignment);
                    }
                }

                // Existing DAL objects.
                var employeeDal = new clsEmployeeMaster();
                var personalDal = new clsEmployeePersonalInfo();
                var addressDal = new clsAddressInfo();
                var photoDal = new clsPhotoMas();
                var employmentDal = new clsEmploymentTypeInfo();
                var shiftDal = new clsShiftMas();
                var contactDal = new clsEmpContactPersonMas();
                var nomineeDal = new clsEmpNomineeMas();
                var statutoryDal = new clsEmployeePersonalIDInfo();
                var familyDal = new clsEmpPersonalFamilyMemberInfo();
                var educationDal = new clsEmpEduQualMas();
                var skillsDal = new clsEmpSkillsMas();
                var experienceDal = new clsEmpWorkExperienceInfo();
                var taxDal = new clsTaxMas();
                var weeklyOffDal = new clsWeeklyOffInfo();
                var leaveDal = new clsLeaveTRList();
                var leaveEntitlementDal = new clsEmpLeaveEntitlementInfo();
                var documentsDal = new clsUploadDocuments();
                var bankDal = new clsBankMas();
                var empBankDetails = new clsEmployeeBankACInfo();
                var salaryDal = new clsSalaryProfile();

                // Master lists used by the Professional Information popup.
                var departmentDal = new clsDepartment();
                var designationDal = new clsDesignation();
                var branchDal = new clsClientBranchInfo();
                var employmentTypeLookupDal = new clsEmploymentTypeInfo();
                var shiftLookupDal = new clsShiftMas();
                var profileCategoryDal = new clsProfileCategoryMasInfo();
                var relationshipDal = new clsRelationship();
                var genderDal = new clsSexMas();
                var bloodGroupDal = new clsBloodGroup();
                var stateDal = new clsStates();
                var countryDal = new clsCountries();

                var employee =
                    employeeDal.GetSelectedEmployeeInfo(employeeId);

                if (employee == null)
                    return NotFound();

                var personal =
                    personalDal.GetEmpPersonalPersonalInfo(employeeId);

                var departments = departmentDal.GetDepartmentList();
                var designations = designationDal.GetDesignationList();
                var branches = branchDal.getBranchInfoList(employeeDal.GetEmployeeClientID(employeeId));
                var employmentTypes = employmentTypeLookupDal.GetEmploymentTypeList();
                var shifts = shiftLookupDal.GetShiftList();
                var profileCategories = profileCategoryDal.GetProfileCategoryList();
                var relationships = relationshipDal.GetRelationshipList();
                var genderOptions = genderDal.GetSexList();
                var bloodGroups = bloodGroupDal.GetBloodGroupList();
                var states = stateDal.GetStateList();
                var countries = countryDal.GetCountryList();
                // Same master list bound to cmbEmpTaxScheme in frmEmployeeMaster.
                var taxSchemes = taxDal.GetTaxList();

                // Keep metadata available even when personal information
                // has not been configured for the employee.
                if (personal == null)
                {
                    return Ok(new
                    {
                        success = true,
                        employeeId = employeeId,
                        employee = employee,
                        departments = departments,
                        designations = designations,
                        branches = branches,
                        employmentTypes = employmentTypes,
                        shifts = shifts,
                        profileCategories = profileCategories,
                        relationships = relationships,
                        genderOptions = genderOptions,
                        bloodGroups = bloodGroups,
                        states = states,
                        countries = countries,
                        taxSchemes = taxSchemes,
                        salaryComponentsGridColumns = salaryComponentsGridColumns,
                        familyMembersGridColumns = familyMembersGridColumns,
                        documentsGridColumns = documentsGridColumns
                    });
                }

                var currentAddress = personal.CurAddressID > 0
                    ? addressDal.GetAddressInfo(
                        Convert.ToInt32(personal.CurAddressID))
                    : null;

                var permanentAddress = personal.PerAddressID > 0
                    ? addressDal.GetAddressInfo(
                        Convert.ToInt32(personal.PerAddressID))
                    : null;

                var reportingManager = employee.EmpRepManID > 0
                    ? employeeDal.GetReportingManagerInfo(
                        employee.EmpRepManID)
                    : null;

                var photo = photoDal.getEmployeePhoto(employeeId);
                var managerPhoto = employee.EmpRepManID > 0
                    ? photoDal.getEmployeePhoto(employee.EmpRepManID)
                    : null;

                var contact = personal.ContactID1 > 0
                    ? contactDal.GetContactInfo(personal.ContactID1)
                    : null;

                var nominee = nomineeDal.GetNomineeInfo(employeeId);

                var statutory =
                    statutoryDal.GetEmpPersonalIDInfo(
                        personal.PersonalInfoID);

                var family =
                    familyDal.GetEmpPersonalFamilyMemberInfo(
                        personal.PersonalInfoID);

                var education =
                    educationDal.GetEduQualListInfo(employeeId);

                var skills =
                    skillsDal.GetSkillsListInfo(employeeId);

                var experience =
                    experienceDal.GetWorkExpListInfo(employeeId);

                var employment =
                    employmentDal.getEmployeeSpecificEmploymentTypeInfo(
                        employeeId);

                var shift =
                    shiftDal.getEmployeeSpecificShiftInfo(employeeId);

                var taxScheme =
                    taxDal.getEmployeeSpecificTaxSchemeModel(employeeId);

                var weeklyOffHistory =
                    weeklyOffDal.getEmployeeSpecificWeeklyOffMasterInfo(
                        employeeId);

                var weeklyOff = weeklyOffHistory == null
                    ? null
                    : weeklyOffHistory
                        .OrderByDescending(x => x.EffectDateFrom)
                        .FirstOrDefault();

                int leaveMasId =
                    leaveDal.getMaxLeaveMasID(employeeId);

                var leaveEntitlements = leaveMasId > 0
                    ? leaveEntitlementDal
                        .getEmployeeLeaveEntitilementList(
                            employeeId, leaveMasId)
                    : null;

                var leaveTransactions =
                    leaveDal.getEmployeeLeaveTRList(employeeId);

                var documents =
                    documentsDal.getEmployeeSpecificDocumentsList(
                        employeeId);

                //var bank =
                //    bankDal.GetEmployeeSpecificBankInfo(employeeId);

                var bank = empBankDetails.getEmployeeSpecificBankAccountInfo(employeeId);

                var salaryProfile =
                    salaryDal.getEmployeeSpecificSalaryProfile(
                        employeeId);

                var salaryComponents =
                    salaryDal.GetEmployeeSpecificSalaryProfileInfo(
                        employeeId);

                string photoBase64 = null;

                if (photo != null &&
                    photo.EmpPhoto != null &&
                    photo.EmpPhoto.Length > 0)
                {
                    photoBase64 =
                        Convert.ToBase64String(photo.EmpPhoto);
                }

                string managerPhotoBase64 = managerPhoto != null &&
                    managerPhoto.EmpPhoto != null && managerPhoto.EmpPhoto.Length > 0
                    ? Convert.ToBase64String(managerPhoto.EmpPhoto)
                    : null;

                // Complete API response.
                return Ok(new
                {
                    success = true,
                    employeeId = employeeId,
                    employee = employee,
                    departments = departments,
                    designations = designations,
                    branches = branches,
                    employmentTypes = employmentTypes,
                    shifts = shifts,
                    profileCategories = profileCategories,
                    relationships = relationships,
                    genderOptions = genderOptions,
                    bloodGroups = bloodGroups,
                    states = states,
                    countries = countries,
                    personal = personal,
                    currentAddress = currentAddress,
                    permanentAddress = permanentAddress,
                    reportingManager = reportingManager,
                    photoBase64 = photoBase64,
                    managerPhotoBase64 = managerPhotoBase64,
                    contactPerson = contact,
                    nominee = nominee,
                    statutory = statutory,
                    familyMembers = family,
                    education = education,
                    skills = skills,
                    previousExperience = experience,
                    employmentType = employment,
                    shift = shift,
                    // Keep the existing string property for Professional Information.
                    taxScheme = taxScheme == null ? "" : taxScheme.TaxTitle,
                    // Full employee-specific tax scheme record supplies TaxSchemeID and EffectiveDate.
                    taxSchemeInfo = taxScheme,
                    // Full master list supplies TaxSchemeID / TaxTitle dropdown options.
                    taxSchemes = taxSchemes,
                    weeklyOff = weeklyOff,
                    weeklyOffHistory = weeklyOffHistory,

                    leaveSummary = new
                    {
                        totalBalance =
                            leaveDal.getBalanceLeave(employeeId),

                        leaveEntitlements = leaveEntitlements,
                        leaveTransactions = leaveTransactions
                    },

                    documents = documents,
                    bank = bank,
                    salaryProfile = salaryProfile,
                    salaryComponents = salaryComponents,

                    // IMPORTANT:
                    // This was missing from the actual API response.
                    // WebStaffSync requires this metadata to configure
                    // Kendo Grid visibility, width and alignment.
                    salaryComponentsGridColumns = salaryComponentsGridColumns,
                    familyMembersGridColumns = familyMembersGridColumns,
                    documentsGridColumns = documentsGridColumns
                });
            }
            catch (Exception ex)
            {
                Trace.TraceError(
                    "Employee profile retrieval failed for EmpID {0}: {1}",
                    employeeId,
                    ex);

                return Content(
                    HttpStatusCode.InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Employee profile information could not be retrieved. Please check the IntegrationService and DALStaffSync configuration."
                    });
            }
        }


        [HttpPost]
        [Route("save-leaves")]
        public IHttpActionResult SaveEmployeeLeaves(EmployeeLeavesSaveRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
            {
                return Content(
                    HttpStatusCode.Unauthorized,
                    new
                    {
                        success = false,
                        message = "The profile request is not authorised."
                    });
            }

            if (input == null || input.EmployeeId <= 0)
                return BadRequest("A valid employee is required.");

            if (input.WeeklyOffMasID <= 0)
                return BadRequest("Please select a valid Weekly Off profile.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                var employee = employeeDal.GetSelectedEmployeeInfo(input.EmployeeId);
                if (employee == null)
                    return NotFound();

                var weeklyOffDal = new clsWeeklyOffInfo();
                var leaveDal = new clsLeaveTRList();
                var leaveEntitlementDal = new clsEmpLeaveEntitlementInfo();

                // Validate the selected Weekly Off master profile.
                var weeklyOffMaster = weeklyOffDal.GetAllWeeklyOffProfiles();
                bool validWeeklyOff = weeklyOffMaster != null &&
                    weeklyOffMaster.Select(
                        "WklyOffMasID = " + input.WeeklyOffMasID
                    ).Length > 0;

                if (!validWeeklyOff)
                    return BadRequest("The selected Weekly Off profile is invalid.");

                // Verify the employee's current assignment before updating it.
                var weeklyHistory =
                    weeklyOffDal.getEmployeeSpecificWeeklyOffMasterInfo(input.EmployeeId);

                var existingWeeklyAssignment = weeklyHistory == null
                    ? null
                    : weeklyHistory.FirstOrDefault(
                        x => x.WeeklyOffID == input.WeeklyOffID);

                if (input.WeeklyOffID > 0 && existingWeeklyAssignment == null)
                {
                    return BadRequest(
                        "The existing Weekly Off assignment could not be verified. Refresh the popup and try again.");
                }

                int leaveMasId = leaveDal.getMaxLeaveMasID(input.EmployeeId);
                if (leaveMasId <= 0 && input.LeaveEntitlements != null &&
                    input.LeaveEntitlements.Count > 0)
                {
                    return BadRequest("The employee's current leave configuration could not be found.");
                }

                var existingEntitlements = leaveMasId > 0
                    ? leaveEntitlementDal.getEmployeeLeaveEntitilementList(
                        input.EmployeeId, leaveMasId)
                    : new System.Collections.Generic.List<LeaveEntitlementInfo>();

                if (existingEntitlements == null)
                    existingEntitlements = new System.Collections.Generic.List<LeaveEntitlementInfo>();

                var requestedItems = input.LeaveEntitlements ??
                    new System.Collections.Generic.List<EmployeeLeaveEntitlementSaveItem>();

                // Validate every submitted row before making any database changes.
                foreach (var item in requestedItems)
                {
                    if (item == null ||
                        item.LeaveEntmtID <= 0 ||
                        item.LeaveMasID != leaveMasId ||
                        item.LeaveTypeID <= 0 ||
                        item.TotalLeaves < 0)
                    {
                        return BadRequest("One or more leave allotment values are invalid.");
                    }

                    var existing = existingEntitlements.FirstOrDefault(x =>
                        x.LeaveEntmtID == item.LeaveEntmtID &&
                        x.EmpID == input.EmployeeId &&
                        x.LeaveMasID == item.LeaveMasID &&
                        x.LeaveTypeID == item.LeaveTypeID);

                    if (existing == null)
                    {
                        return BadRequest(
                            "A leave entitlement could not be verified. Refresh the popup and try again.");
                    }

                    if (item.TotalLeaves < existing.UsedLeaves)
                    {
                        return BadRequest(
                            "Total Leaves Allotted cannot be less than Total Utilised Leaves for " +
                            existing.LeaveTypeTitle + ".");
                    }
                }

                // Update the current employee Weekly Off assignment, or create
                // the first assignment if the employee has no assignment yet.
                int weeklyOffResult;
                if (existingWeeklyAssignment != null)
                {
                    weeklyOffResult = weeklyOffDal.UpdateEmployeeSpecificWeeklyInfo(
                        existingWeeklyAssignment.WeeklyOffID,
                        input.EmployeeId,
                        input.WeeklyOffMasID,
                        existingWeeklyAssignment.EffectDateFrom);
                }
                else
                {
                    weeklyOffResult = weeklyOffDal.InsertEmployeeSpecificWeeklyInfo(
                        input.EmployeeId,
                        input.WeeklyOffMasID,
                        DateTime.Today);
                }

                if (weeklyOffResult <= 0)
                {
                    return Ok(new
                    {
                        success = false,
                        message = "Weekly Off information could not be saved. Leave allotments were not updated."
                    });
                }

                // Preserve the already-utilised leave count. Only the allotted
                // and available balances are recalculated.
                foreach (var item in requestedItems)
                {
                    var existing = existingEntitlements.First(x =>
                        x.LeaveEntmtID == item.LeaveEntmtID);

                    decimal newBalanceLeaves = item.TotalLeaves - existing.UsedLeaves;

                    int updateResult = leaveEntitlementDal.UpadateLeaveEntitlementInfo(
                        existing.LeaveEntmtID,
                        input.EmployeeId,
                        existing.LeaveMasID,
                        existing.LeaveTypeID,
                        item.TotalLeaves,
                        newBalanceLeaves,
                        existing.OrderID);

                    if (updateResult <= 0)
                    {
                        return Ok(new
                        {
                            success = false,
                            message = "Weekly Off was saved, but a leave allotment could not be updated. Please refresh and verify the employee's leave information."
                        });
                    }
                }

                return Ok(new
                {
                    success = true,
                    message = "Weekly Off and Leave Allotment information saved successfully."
                });
            }
            catch (Exception ex)
            {
                Trace.TraceError(
                    "SaveEmployeeLeaves failed for employee {0}: {1}",
                    input.EmployeeId,
                    ex);

                return InternalServerError();
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey =
                ConfigurationManager.AppSettings[
                    "WebStaffSyncProfileApiKey"];

            string suppliedKey = null;

            if (Request.Headers.Contains(
                "X-StaffSync-Profile-Key"))
            {
                suppliedKey = Request.Headers
                    .GetValues("X-StaffSync-Profile-Key")
                    .FirstOrDefault();
            }

            if (string.IsNullOrWhiteSpace(configuredKey) ||
                configuredKey ==
                    "REPLACE_WITH_A_LONG_RANDOM_SECRET" ||
                string.IsNullOrWhiteSpace(suppliedKey))
            {
                return false;
            }

            // Compare fixed-length SHA-256 digests to avoid a simple
            // character-by-character secret comparison.
            using (var sha = SHA256.Create())
            {
                byte[] expected = sha.ComputeHash(
                    Encoding.UTF8.GetBytes(configuredKey));

                byte[] actual = sha.ComputeHash(
                    Encoding.UTF8.GetBytes(suppliedKey));

                int difference =
                    expected.Length ^ actual.Length;

                for (int i = 0; i < expected.Length; i++)
                {
                    difference |= expected[i] ^ actual[i];
                }

                return difference == 0;
            }
        }

    public class EmployeeLeavesSaveRequest
    {
        public int EmployeeId { get; set; }
        public int WeeklyOffMasID { get; set; }
        public int WeeklyOffID { get; set; }
        public string WeeklyOffEffectiveDateFrom { get; set; }
        public System.Collections.Generic.List<EmployeeLeaveEntitlementSaveItem> LeaveEntitlements { get; set; }
            = new System.Collections.Generic.List<EmployeeLeaveEntitlementSaveItem>();
    }

    public class EmployeeLeaveEntitlementSaveItem
    {
        public int LeaveEntmtID { get; set; }
        public int LeaveMasID { get; set; }
        public int LeaveTypeID { get; set; }
        public int OrderID { get; set; }
        public decimal TotalLeaves { get; set; }
    }
    }
}

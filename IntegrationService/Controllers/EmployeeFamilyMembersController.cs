using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Web.Http;
using DALStaffSync;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/employee-family-members")]
    public sealed class EmployeeFamilyMembersController : ApiController
    {
        [HttpPost]
        [Route("save/{adminEmployeeId:int}")]
        public IHttpActionResult Save(int adminEmployeeId, [FromBody] FamilyMemberSaveRequest model)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The request is not authorised." });
            if (adminEmployeeId <= 0 || model == null || model.EmployeeId <= 0 || model.PersonalInfoId <= 0)
                return BadRequest("A valid employee and personal information record are required.");
            if (string.IsNullOrWhiteSpace(model.FamMemName) || string.IsNullOrWhiteSpace(model.FamMemRelationship))
                return BadRequest("Member Name and Relationship are required.");
            DateTime dob;
            if (!DateTime.TryParseExact(model.FamMemDOB, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out dob))
                return BadRequest("Please enter a valid Date Of Birth.");
            if (dob.Date > DateTime.Today)
                return BadRequest("Date Of Birth cannot be in the future.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0 || employeeDal.GetEmployeeClientID(model.EmployeeId) != clientId)
                    return NotFound();

                var personalDal = new clsEmployeePersonalInfo();
                var personal = personalDal.GetEmpPersonalPersonalInfo(model.EmployeeId);
                if (personal == null || personal.PersonalInfoID != model.PersonalInfoId)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Employee personal information does not match the selected employee." });

                var familyDal = new clsEmpPersonalFamilyMemberInfo();
                int savedId;
                if (model.EmpPerFamInfoID > 0)
                {
                    var existing = familyDal.GetEmpPersonalFamilyMemberInfo(model.PersonalInfoId);
                    bool belongs = existing != null && existing.Any(x => x.EmpPerFamInfoID == model.EmpPerFamInfoID);
                    if (!belongs) return NotFound();
                    savedId = familyDal.UpdateEmployeePersonalFamilyMemberInfo(
                        model.EmpPerFamInfoID, model.PersonalInfoId, model.FamMemName.Trim(), dob,
                        model.FamMemAge, model.FamMemRelationship.Trim(), model.FamMemAddr1 ?? "",
                        model.FamMemAddr2 ?? "", model.FamMemArea ?? "", model.FamMemCity ?? "",
                        model.FamMemState ?? "", model.FamMemPIN ?? "", model.FamMemCountry ?? "",
                        model.FamMemContactNumber ?? "", model.FamMemMailID ?? "",
                        model.FamMemBloodGroup ?? "", model.FamMemInsuranceEnrolled);
                }
                else
                {
                    savedId = familyDal.InsertEmployeePersonalFamilyMemberInfo(
                        0, model.PersonalInfoId, model.FamMemName.Trim(), dob,
                        model.FamMemAge, model.FamMemRelationship.Trim(), model.FamMemAddr1 ?? "",
                        model.FamMemAddr2 ?? "", model.FamMemArea ?? "", model.FamMemCity ?? "",
                        model.FamMemState ?? "", model.FamMemPIN ?? "", model.FamMemCountry ?? "",
                        model.FamMemContactNumber ?? "", model.FamMemMailID ?? "",
                        model.FamMemBloodGroup ?? "", model.FamMemInsuranceEnrolled);
                }
                if (savedId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Family member information could not be saved." });

                return Ok(new { success = true, message = "Family member information saved successfully.", familyMemberId = savedId });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Family member save failed for EmpID {0}: {1}", model.EmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "Family member information could not be saved. Please check the IntegrationService log." });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = System.Configuration.ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (string.IsNullOrWhiteSpace(configuredKey) || configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" ||
                string.IsNullOrWhiteSpace(suppliedKey)) return false;
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] expected = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(configuredKey));
                byte[] actual = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(suppliedKey));
                int diff = expected.Length ^ actual.Length;
                for (int i = 0; i < expected.Length; i++) diff |= expected[i] ^ actual[i];
                return diff == 0;
            }
        }
    }

    public sealed class FamilyMemberSaveRequest
    {
        public int EmployeeId { get; set; }
        public int PersonalInfoId { get; set; }
        public int EmpPerFamInfoID { get; set; }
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
    }
}

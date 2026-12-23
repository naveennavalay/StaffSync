using System;
using System.Globalization;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Http;
using DALStaffSync;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/employee-statutory-information")]
    public sealed class EmployeeStatutoryInformationController : ApiController
    {
        public sealed class SaveStatutoryRequest
        {
            public int EmployeeId { get; set; }
            public string PassportNumber { get; set; }
            public string IssueDate { get; set; }
            public string RenewalDate { get; set; }
            public string AadhaarCardNumber { get; set; }
            public string VoterCardNumber { get; set; }
            public string PANNumber { get; set; }
            public string ID1 { get; set; }
            public string ID2 { get; set; }
            public string ID3 { get; set; }
            public string ID4 { get; set; }
            public string ID5 { get; set; }
            public bool PFApplicable { get; set; }
            public string PFAccNumber { get; set; }
            public string PFJoiningDate { get; set; }
            public string PFRelievingDate { get; set; }
            public bool PTApplicable { get; set; }
            public string PTAccNumber { get; set; }
            public bool ESIApplicable { get; set; }
            public string ESIAccNumber { get; set; }
            public string ESIDispensary { get; set; }
            public bool NPSApplicable { get; set; }
            public string NPSAccNumber { get; set; }
        }

        [HttpPost, Route("save/{adminEmployeeId:int}")]
        public IHttpActionResult Save(int adminEmployeeId, SaveStatutoryRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest()) return UnauthorizedResult("The statutory information request is not authorised.");
            if (adminEmployeeId <= 0 || input == null || input.EmployeeId <= 0)
                return BadRequest("A valid administrator and employee are required.");

            try
            {
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0 || employeeDal.GetEmployeeClientID(input.EmployeeId) != clientId)
                    return NotFound();

                var employee = employeeDal.GetSelectedEmployeeInfo(input.EmployeeId);
                if (employee == null) return NotFound();

                var personalDal = new clsEmployeePersonalInfo();
                var personal = personalDal.GetEmpPersonalPersonalInfo(input.EmployeeId);
                if (personal == null || personal.PersonalInfoID <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Employee Personal Information could not be resolved. No statutory data was saved." });

                DateTime issueDate, renewalDate;
                if (!TryDate(input.IssueDate, out issueDate))
                    return BadRequest("Enter a valid Passport Issue Date.");
                if (!TryDate(input.RenewalDate, out renewalDate))
                    return BadRequest("Enter a valid Passport Renewal Date.");
                if (renewalDate < issueDate)
                    return BadRequest("Passport Renewal Date cannot be earlier than Passport Issue Date.");

                if (String.IsNullOrWhiteSpace(input.PassportNumber) ||
                    String.IsNullOrWhiteSpace(input.AadhaarCardNumber) ||
                    String.IsNullOrWhiteSpace(input.VoterCardNumber) ||
                    String.IsNullOrWhiteSpace(input.PANNumber) ||
                    String.IsNullOrWhiteSpace(input.ID1))
                    return BadRequest("Passport Number, Aadhaar Number, Voter Card Number, PAN and UAN are required.");

                DateTime pfJoiningDate = personal.DOJ;
                if (input.PFApplicable && !TryDate(input.PFJoiningDate, out pfJoiningDate))
                    return BadRequest("Enter a valid PF Joining Date.");
                DateTime? pfRelievingDate = null;
                DateTime parsedRelieving;
                if (!String.IsNullOrWhiteSpace(input.PFRelievingDate))
                {
                    if (!TryDate(input.PFRelievingDate, out parsedRelieving))
                        return BadRequest("Enter a valid PF Relieving Date.");
                    pfRelievingDate = parsedRelieving.Date;
                    if (pfRelievingDate.Value.Date > DateTime.Today)
                        return BadRequest("PF Relieving Date cannot be a future date.");
                    if (input.PFApplicable && pfRelievingDate.Value.Date < pfJoiningDate.Date)
                        return BadRequest("PF Relieving Date cannot be earlier than PF Joining Date.");
                }
                if (input.PFApplicable && pfJoiningDate.Date > DateTime.Today)
                    return BadRequest("PF Joining Date cannot be a future date.");

                if (input.PFApplicable && String.IsNullOrWhiteSpace(input.PFAccNumber))
                    return BadRequest("PF Account Number is required when PF is applicable.");
                if (input.PTApplicable && String.IsNullOrWhiteSpace(input.PTAccNumber))
                    return BadRequest("Professional Tax Number is required when PT is applicable.");
                if (input.ESIApplicable && (String.IsNullOrWhiteSpace(input.ESIAccNumber) || String.IsNullOrWhiteSpace(input.ESIDispensary)))
                    return BadRequest("ESI Account Number and Dispensary Name are required when ESI is applicable.");
                if (input.NPSApplicable && String.IsNullOrWhiteSpace(input.NPSAccNumber))
                    return BadRequest("NPS Number is required when NPS is applicable.");

                // Match desktop checkbox validation: statutory facilities must be enabled for the employee's client.
                var clientRules = new clsClientStatutory().getClientStatutory(clientId);
                if (clientRules == null) return Content(HttpStatusCode.Conflict, new { success = false, message = "Client statutory configuration could not be loaded." });
                if (input.PFApplicable && !clientRules.EnablePF) return BadRequest("Provident Fund (PF) is not enabled for this client. Please contact the system administrator.");
                if (input.PTApplicable && !clientRules.EnablePT) return BadRequest("Professional Tax (PT) is not enabled for this client. Please contact the system administrator.");
                if (input.ESIApplicable && !clientRules.EnableESI) return BadRequest("Employee State Insurance (ESI) is not enabled for this client. Please contact the system administrator.");
                if (input.NPSApplicable && !clientRules.EnableNPS) return BadRequest("National Pension Scheme (NPS) is not enabled for this client. Please contact the system administrator.");

                var dal = new clsEmployeePersonalIDInfo();
                var existing = dal.GetEmpPersonalIDInfo(personal.PersonalInfoID);
                int result;
                if (existing != null && existing.EmpGovtID > 0)
                    result = dal.UpdateEmployeePersonalIDInfo(existing.EmpGovtID, personal.PersonalInfoID,
                        input.AadhaarCardNumber.Trim(), input.VoterCardNumber.Trim(), input.PANNumber.Trim(),
                        input.PassportNumber.Trim(), issueDate, renewalDate, (input.ID1 ?? "").Trim(),
                        (input.ID2 ?? "").Trim(), (input.ID3 ?? "").Trim(), (input.ID4 ?? "").Trim(), (input.ID5 ?? "").Trim(),
                        input.PFApplicable, (input.PFAccNumber ?? "").Trim(), pfJoiningDate, pfRelievingDate,
                        input.PTApplicable, (input.PTAccNumber ?? "").Trim(), input.ESIApplicable,
                        (input.ESIAccNumber ?? "").Trim(), (input.ESIDispensary ?? "").Trim(),
                        input.NPSApplicable, (input.NPSAccNumber ?? "").Trim());
                else
                    result = dal.InsertEmployeePersonalIDInfo(personal.PersonalInfoID,
                        input.AadhaarCardNumber.Trim(), input.VoterCardNumber.Trim(), input.PANNumber.Trim(),
                        input.PassportNumber.Trim(), issueDate, renewalDate, (input.ID1 ?? "").Trim(),
                        (input.ID2 ?? "").Trim(), (input.ID3 ?? "").Trim(), (input.ID4 ?? "").Trim(), (input.ID5 ?? "").Trim(),
                        input.PFApplicable, (input.PFAccNumber ?? "").Trim(), pfJoiningDate, pfRelievingDate,
                        input.PTApplicable, (input.PTAccNumber ?? "").Trim(), input.ESIApplicable,
                        (input.ESIAccNumber ?? "").Trim(), (input.ESIDispensary ?? "").Trim(),
                        input.NPSApplicable, (input.NPSAccNumber ?? "").Trim());

                if (result <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Statutory information could not be saved. Please verify the employee statutory record and database." });

                return Ok(new { success = true, message = "Statutory information saved successfully." });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Statutory information save failed for employee {0}: {1}", input.EmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = "Statutory information could not be saved. Please check the IntegrationService log." });
            }
        }

        private static bool TryDate(string value, out DateTime date)
        {
            return DateTime.TryParseExact(value, new[] { "yyyy-MM-dd", "dd-MMM-yyyy", "dd-MM-yyyy" },
                CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        private IHttpActionResult UnauthorizedResult(string message) =>
            Content(HttpStatusCode.Unauthorized, new { success = false, message });

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (String.IsNullOrWhiteSpace(configuredKey) || String.IsNullOrWhiteSpace(suppliedKey)) return false;
            byte[] a = Encoding.UTF8.GetBytes(configuredKey), b = Encoding.UTF8.GetBytes(suppliedKey);
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}

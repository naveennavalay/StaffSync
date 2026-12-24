using System;
using System.Collections.Generic;
using System.Configuration;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Http;
using DALStaffSync;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/employee-salary-profile")]
    public sealed class EmployeeSalaryProfileController : ApiController
    {
        public sealed class SalaryProfileComponentRequest
        {
            public int SalProDetID { get; set; }
            public int HeaderID { get; set; }
            public string HeaderTitle { get; set; }
            public string HeaderType { get; set; }
            public string CalcFormula { get; set; }
            public decimal AllowanceAmount { get; set; }
            public decimal DeductionAmount { get; set; }
            public decimal ReimbursmentAmount { get; set; }
            public int OrderID { get; set; }
        }

        public sealed class SaveSalaryProfileRequest
        {
            public int EmployeeId { get; set; }
            public int SalaryProfileId { get; set; }
            public int TaxSchemeId { get; set; }
            public string EffectiveFrom { get; set; }
            public List<SalaryProfileComponentRequest> Components { get; set; }
        }

        [HttpPost]
        [Route("save/{adminEmployeeId:int}")]
        public IHttpActionResult Save(int adminEmployeeId, SaveSalaryProfileRequest input)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The Salary Profile request is not authorised." });

            if (adminEmployeeId <= 0 || input == null || input.EmployeeId <= 0)
                return BadRequest("A valid administrator and employee are required.");

            if (input.SalaryProfileId <= 0 || input.TaxSchemeId <= 0)
                return BadRequest("A valid Salary Profile and Tax Scheme are required.");

            if (input.Components == null || input.Components.Count == 0)
                return BadRequest("At least one Salary Profile component is required.");

            DateTime effectiveFrom;
            if (!DateTime.TryParseExact(input.EffectiveFrom,
                new[] { "yyyy-MM-dd", "dd-MMM-yyyy", "dd-MM-yyyy" },
                CultureInfo.InvariantCulture, DateTimeStyles.None, out effectiveFrom))
                return BadRequest("Enter a valid Effective From date.");

            foreach (var component in input.Components)
            {
                // frmEmployeeMaster.cs passes SalProDetID directly to
                // InsertEmployeeSalaryDetailsInfo, and employee-specific
                // salary component records can legitimately contain 0.
                // Do not reject 0 here; only negative IDs are invalid.
                if (component.SalProDetID < 0 || component.HeaderID <= 0 ||
                    String.IsNullOrWhiteSpace(component.HeaderTitle) ||
                    String.IsNullOrWhiteSpace(component.HeaderType))
                    return BadRequest("One or more Salary Profile components contain invalid master information.");

                if (component.AllowanceAmount < 0 || component.DeductionAmount < 0 ||
                    component.ReimbursmentAmount < 0)
                    return BadRequest("Salary component amounts cannot be negative.");

                string type = component.HeaderType.Trim().ToLowerInvariant();
                if (type == "allowences" || type == "allowances")
                {
                    if (component.DeductionAmount != 0 || component.ReimbursmentAmount != 0)
                        return BadRequest("Only Allowance Amount can be entered for Allowances rows.");
                }
                else if (type == "deductions")
                {
                    if (component.AllowanceAmount != 0 || component.ReimbursmentAmount != 0)
                        return BadRequest("Only Deduction Amount can be entered for Deductions rows.");
                }
                else if (type == "reimbursement" || type == "reimbursements")
                {
                    if (component.AllowanceAmount != 0 || component.DeductionAmount != 0)
                        return BadRequest("Only Reimbursement Amount can be entered for Reimbursement rows.");
                }
            }

            try
            {
                var employeeDal = new clsEmployeeMaster();
                int adminClientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                int employeeClientId = employeeDal.GetEmployeeClientID(input.EmployeeId);
                if (adminClientId <= 0 || employeeClientId != adminClientId)
                    return NotFound();

                if (employeeDal.GetSelectedEmployeeInfo(input.EmployeeId) == null)
                    return NotFound();

                // Follow frmEmployeeMaster.cs modify Save sequence:
                // 1. Insert employee salary profile assignment.
                var employeeSalaryProfileDal = new clsEmployeeSalaryProfileInfo();
                int employeeSalaryProfileId =
                    employeeSalaryProfileDal.InsertEmployeeEmployeeSalaryProfileInfo(
                        input.EmployeeId, input.SalaryProfileId, DateTime.Now);

                if (employeeSalaryProfileId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Employee Salary Profile assignment could not be saved." });

                // 2. Create the salary master record using the same arguments as desktop.
                var payrollDal = new clsEmpPayroll();
                int employeeSalaryId = payrollDal.InsertEmployeeSalaryMasterInfo(
                    input.EmployeeId, DateTime.Now, "Jan - 1900",
                    1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, false);

                if (employeeSalaryId <= 0)
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "Employee Salary Master record could not be created." });

                // 3. Save every component, preserving the desktop method and field order.
                int rowCounter = 1;
                foreach (var component in input.Components.OrderBy(x => x.OrderID))
                {
                    int detailId = payrollDal.InsertEmployeeSalaryDetailsInfo(
                        employeeSalaryId,
                        component.SalProDetID,
                        component.HeaderID,
                        component.HeaderTitle,
                        component.HeaderType,
                        component.CalcFormula ?? String.Empty,
                        component.AllowanceAmount,
                        component.DeductionAmount,
                        component.ReimbursmentAmount,
                        rowCounter);

                    if (detailId <= 0)
                        return Content(HttpStatusCode.Conflict, new
                        {
                            success = false,
                            message = "A Salary Profile component could not be saved. The salary master record may already have been created; please verify the database before retrying."
                        });

                    rowCounter++;
                }

                // 4. Match the desktop modify workflow for Tax Scheme and Effective From.
                var taxDal = new clsTaxMas();
                // The desktop Save handler invokes this method without consuming a return value.
                // Keep the same call contract here; DAL exceptions are handled by the catch block.
                taxDal.UpdateEmployeeTaxSchemeModel(
                    input.EmployeeId, input.EmployeeId, input.TaxSchemeId, effectiveFrom);

                return Ok(new
                {
                    success = true,
                    message = "Salary Profile changes have been saved successfully. Approved changes will take effect from the next monthly payroll cycle."
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(
                    "Salary Profile save failed for employee {0}: {1}", input.EmployeeId, ex);
                return Content(HttpStatusCode.InternalServerError, new
                {
                    success = false,
                    message = "Salary Profile could not be saved. Please check the IntegrationService log and verify whether any earlier insert in this save sequence completed."
                });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault()
                : null;

            if (String.IsNullOrWhiteSpace(configuredKey) ||
                configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" ||
                String.IsNullOrWhiteSpace(suppliedKey))
                return false;

            using (var sha = SHA256.Create())
            {
                byte[] expected = sha.ComputeHash(Encoding.UTF8.GetBytes(configuredKey));
                byte[] actual = sha.ComputeHash(Encoding.UTF8.GetBytes(suppliedKey));
                int difference = expected.Length ^ actual.Length;
                for (int i = 0; i < expected.Length; i++)
                    difference |= expected[i] ^ actual[i];
                return difference == 0;
            }
        }
    }
}

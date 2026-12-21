using Microsoft.Office.Interop.Excel;
using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace StaffSync
{
    public partial class frmLeavesMaster : Form
    {
        DALStaffSync.clsEmployeeMaster objEmployeeMaster = new DALStaffSync.clsEmployeeMaster();
        DALStaffSync.clsDepartment objDepartment = new DALStaffSync.clsDepartment();
        DALStaffSync.clsDesignation objDesignation = new DALStaffSync.clsDesignation();
        DALStaffSync.clsLeaveTypeMas objLeaveTypeInfo = new DALStaffSync.clsLeaveTypeMas();
        DALStaffSync.clsEmpMnthlyAttdInfo objEmpMnthlyAttdInfo = new DALStaffSync.clsEmpMnthlyAttdInfo();
        DALStaffSync.clsAttendanceMas objAttendanceMas = new DALStaffSync.clsAttendanceMas();
        DALStaffSync.clsLeaveTRList objLeaveTRList = new DALStaffSync.clsLeaveTRList();
        DALStaffSync.clsLogin objLogin = new DALStaffSync.clsLogin();
        DALStaffSync.clsAttendanceMas objAttendanceInfo = new DALStaffSync.clsAttendanceMas();
        clsImpageOperation objImpageOperation = new clsImpageOperation();
        DALStaffSync.clsEmpLeaveEntitlementInfo objEmpLeaveEntitlementInfo = new DALStaffSync.clsEmpLeaveEntitlementInfo();
        //Download objDownload = new Download();
        DALStaffSync.clsPhotoMas objPhotoMas = new DALStaffSync.clsPhotoMas();
        frmDashboard objDashboard = (frmDashboard) System.Windows.Forms.Application.OpenForms["frmDashboard"];
        UserRolesAndResponsibilitiesInfo objTempCurrentlyLoggedInUserInfo = new UserRolesAndResponsibilitiesInfo();
        ClientFinYearInfo objTempClientFinYearInfo = new ClientFinYearInfo();
        DALStaffSync.clsAuditLog objAuditLog = new DALStaffSync.clsAuditLog();

        string strActionStatement = "";
        private Dictionary<string, object> _originalValues;

        public frmLeavesMaster()
        {
            InitializeComponent();
        }

        public frmLeavesMaster(UserRolesAndResponsibilitiesInfo objCurrentlyLoggedInUserRolesAndResponsibilitiesInfo)
        {
            InitializeComponent();
            objTempCurrentlyLoggedInUserInfo = objCurrentlyLoggedInUserRolesAndResponsibilitiesInfo;
        }

        public frmLeavesMaster(UserRolesAndResponsibilitiesInfo objCurrentlyLoggedInUserRolesAndResponsibilitiesInfo, ClientFinYearInfo objSelectedClientFinYearInfo)
        {
            InitializeComponent();
            objTempCurrentlyLoggedInUserInfo = objCurrentlyLoggedInUserRolesAndResponsibilitiesInfo;
            objTempClientFinYearInfo = objSelectedClientFinYearInfo;
            ModelStaffSync.CurrentUser.ClientID = objTempClientFinYearInfo.ClientID;
        }

        private void btnCloseMe_Click(object sender, EventArgs e)
        {
            if (lblActionMode.Text != "")
            {
                if (MessageBox.Show("Changes will be discarded. \nAre you sure to continue", "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
                {
                    return;
                }
            }
            objDashboard.lblDashboardTitle.Text = "Dashboard";
            objDashboard.sptrDashboardContainer.Visible = true;
            objDashboard.grpDashboardDateRange.Visible = true;
            objDashboard.refreshDashboardCharts();
            this.Close();
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            if (lblActionMode.Text == "add")
            {
                if (MessageBox.Show("Changes will be discarded. \nAre you sure to continue", "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
                {
                    return;
                }
            }
            else if (lblActionMode.Text == "modify")
            {
                if (MessageBox.Show("Changes will be discarded. \nAre you sure to continue", "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
                {
                    return;
                }
            }
            else if (lblActionMode.Text == "delete")
            {
                if (MessageBox.Show("Changes will be discarded. \nAre you sure to continue", "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
                {
                    return;
                }
            }
            lblActionMode.Text = "";
            onCancelButtonClick();
            disableControls();
            clearControls();
            errValidator.Clear();
        }

        private void picRefreshLeaveTRList_Click(object sender, EventArgs e)
        {
            RefreshLeavesHistoryList();
        }

        private void btnModifyDetails_Click(object sender, EventArgs e)
        {
            lblActionMode.Text = "modify";
            onModifyButtonClick();
            clearControls();
            enableControls();
            lblEmpID.Text = "";            
            txtEmpCode.Text = "";
            errValidator.Clear();

            cmbDepartment.DataSource = objDepartment.GetDepartmentList();
            cmbDepartment.DisplayMember = "DepartmentTitle";
            cmbDepartment.ValueMember = "DepartmentID";
            cmbDepartment.SelectedIndex = 0;

            cmbDesignation.DataSource = objDesignation.GetDesignationList();
            cmbDesignation.DisplayMember = "DesignationTitle";
            cmbDesignation.ValueMember = "DesignationID";
            cmbDesignation.SelectedIndex = 0;

            cmbLeaveType.DataSource = objLeaveTypeInfo.GetLeaveTypeList();
            cmbLeaveType.DisplayMember = "LeaveTypeTitle";
            cmbLeaveType.ValueMember = "LeaveTypeID";
            cmbLeaveType.SelectedIndex = 0;

            LeaveDurationList();
        }

        private void LeaveDurationList()
        {
            cmbDuration.Items.Clear();
            cmbDuration.Items.Add("Full Day");
            cmbDuration.Items.Add("First Half");
            cmbDuration.Items.Add("Second Half");
            cmbDuration.SelectedIndex = 0;
        }

        private void btnGenerateDetails_Click(object sender, EventArgs e)
        {
            if (CurrentUser.ClientID == 0)
            {
                MessageBox.Show("Please select client and financial year from dashboard.", "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            
            string strValidationMessage = objLogin.ValidateUserRolesAndResponsibilitiesInfo(objTempCurrentlyLoggedInUserInfo.EmpID, "add");
            if (strValidationMessage != "Success")
            {
                MessageBox.Show(strValidationMessage, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            
            lblActionMode.Text = "add";
            onGenerateButtonClick();
            clearControls();
            enableControls();
            errValidator.Clear();

            cmbDepartment.DataSource = objDepartment.GetDepartmentList();
            cmbDepartment.DisplayMember = "DepartmentTitle";
            cmbDepartment.ValueMember = "DepartmentID";
            cmbDepartment.SelectedIndex = 0;

            cmbDesignation.DataSource = objDesignation.GetDesignationList();
            cmbDesignation.DisplayMember = "DesignationTitle";
            cmbDesignation.ValueMember = "DesignationID";
            cmbDesignation.SelectedIndex = 0;

            cmbLeaveType.DataSource = objLeaveTypeInfo.GetLeaveTypeList();
            cmbLeaveType.DisplayMember = "LeaveTypeTitle";
            cmbLeaveType.ValueMember = "LeaveTypeID";
            cmbLeaveType.SelectedIndex = 0;

            LeaveDurationList();
        }

        private void btnRemoveDetails_Click(object sender, EventArgs e)
        {

        }

        private void btnSaveDetails_Click(object sender, EventArgs e)
        {
            string strValidationMessage = objLogin.ValidateUserRolesAndResponsibilitiesInfo(objTempCurrentlyLoggedInUserInfo.EmpID, "");
            if (strValidationMessage != "Success")
            {
                MessageBox.Show(strValidationMessage, "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            
            this.Cursor = Cursors.WaitCursor;

            if (!ValidateLeaveForm())
            {
                this.Cursor = Cursors.Default;
                return;
            }

            int employeeLeaveTRID = 0;

            bool AttendanceEntryAlreadyExist = false;

            if (lblCancelStatus.Text == "")
            {
                AttendanceEntryAlreadyExist = objLeaveTRList.AttendanceExistsForToday(Convert.ToInt16(lblEmpID.Text.ToString()), Convert.ToDateTime(txtLeaveDateFrom.Text), cmbLeaveType.SelectedIndex + 1, cmbDuration.Text.ToString());
                if (AttendanceEntryAlreadyExist)
                {
                    MessageBox.Show(cmbLeaveType.Text + " - Leave already applied for the selected date.\nPlease verify once again to continue.", "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    this.Cursor = Cursors.Default;
                    return;
                }

                string attendanceStatus = objEmpMnthlyAttdInfo.getMonthlyAttendanceInfo(Convert.ToInt16(lblEmpID.Text.ToString()), Convert.ToDateTime(txtLeaveDateFrom.Text), "");
                if (attendanceStatus != "")
                {
                    if (MessageBox.Show("Attendance is already marked as \"" + attendanceStatus + "\" for the selected date. \nAre you sure to continue with applying leave.?", "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
                    {
                        this.Cursor = Cursors.Default;
                        return;
                    }
                }

                if(MessageBox.Show("You are about to apply : \nLeave Type : " + cmbLeaveType.Text + "\nDated on : " + Convert.ToDateTime(txtLeaveDateFrom.Text).ToString("dd-MMM-yyyy") + ".\nPlease confirm once again before you continue.", "Staffsync", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
                {
                    this.Cursor = Cursors.Default;
                    return;
                }
            }

            if(lblLeaveIsPaid.Text == "lop")
            {
                if (MessageBox.Show("Selected \"" + cmbLeaveType.Text + "\" leave is unpaid leave and will be considered as \"Approved\" directly. \nContinuing with this leave, will affect the Salary calculation.\n\nAre you sure to continue", "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {

                    EmployeeAttendanceInfo objEmployeeAttendanceInfo = objAttendanceMas.GetEmployeeSpecificDailyAttendanceInfo(Convert.ToInt16(lblEmpID.Text.ToString()), Convert.ToDateTime(txtLeaveDateFrom.Text));

                    employeeLeaveTRID = objLeaveTRList.InsertLeaveTransaction(Convert.ToInt16(lblEmpID.Text.ToString()), cmbLeaveType.SelectedIndex + 1, DateTime.Now, txtLeaveNote.Text.Trim(), Convert.ToDateTime(txtLeaveDateFrom.Text), Convert.ToDateTime(txtLeaveDateTo.Text), Convert.ToDecimal(txtActualLeaveDays.Text), cmbDuration.Text.ToString(), DateTime.Now, "Approved : Approved", DateTime.Now, "Not Rejected", Convert.ToInt16(lblEmpRepManID.Text.ToString()));
                    objLeaveTRList.UpdateSpecificLeaveTypeBalance(Convert.ToInt16(lblLeaveMasID.Text.ToString()), Convert.ToInt16(cmbLeaveType.SelectedIndex + 1), (Convert.ToDecimal(lblSpecificLeaveBalance.Text.ToString()) - Convert.ToDecimal(txtActualLeaveDays.Text.ToString())));

                    if (objEmployeeAttendanceInfo.AttStatus == null)
                        objAttendanceInfo.InsertDailyAttendance(Convert.ToInt16(lblEmpID.Text.ToString()), Convert.ToDateTime(txtLeaveDateFrom.Text.ToString()), "Leave : " + cmbDuration.Text + " - Loss Of Pay", 0);
                    else if (objEmployeeAttendanceInfo.AttStatus != "")
                        objAttendanceInfo.UpdateDailyAttendance(Convert.ToInt16(lblEmpID.Text.ToString()), Convert.ToDateTime(txtLeaveDateFrom.Text.ToString()), objEmployeeAttendanceInfo.AttStatus + ", " + "Leave : " + cmbDuration.Text + " - Loss Of Pay", 0);

                    RefreshLeavesHistoryList();
                    MessageBox.Show("Details inserted successfully", "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    objTempCurrentlyLoggedInUserInfo = objLogin.GetUserRolesAndResponsibilitiesInfo(Convert.ToInt16(objTempCurrentlyLoggedInUserInfo.EmpID.ToString()));

                    onSaveButtonClick();
                    disableControls();
                    clearControls();
                    errValidator.Clear();
                    this.Cursor = Cursors.Default;
                }
                this.Cursor = Cursors.Default;
                return;
            }

            var updatedValues = AuditLogger.getOriginalValues(this);
            var onlyChangedValues = (dynamic)null;

            strActionStatement = "";

            if (lblActionMode.Text == "add")
            {
                strActionStatement = "LeaveMasterNewUpdates";
                onlyChangedValues = AuditLogger.getUpdatedValues(_originalValues, updatedValues, true);

                if (lblCancelStatus.Text == "")
                {
                    if (cmbDuration.SelectedIndex == 0)
                    {
                        DateTime LeaveDate = Convert.ToDateTime(txtLeaveDateFrom.Text);
                        for (int iLeaveCounter = 1; iLeaveCounter <= Convert.ToInt16(txtActualLeaveDays.Text); iLeaveCounter++)
                        {
                            employeeLeaveTRID = objLeaveTRList.InsertLeaveTransaction(Convert.ToInt16(lblEmpID.Text.ToString()), cmbLeaveType.SelectedIndex + 1, DateTime.Now, txtLeaveNote.Text.Trim(), Convert.ToDateTime(LeaveDate.ToString("dd-MM-yyyy")), Convert.ToDateTime(LeaveDate.ToString("dd-MM-yyyy")), Convert.ToDecimal(1), cmbDuration.Text.ToString(), DateTime.Now, "Not yet Approved", DateTime.Now, "Not yet Rejected", Convert.ToInt16(lblEmpRepManID.Text.ToString()));
                            LeaveDate = Convert.ToDateTime(txtLeaveDateFrom.Text).AddDays(iLeaveCounter);
                        }
                        objLeaveTRList.UpdateSpecificLeaveTypeBalance(Convert.ToInt16(lblLeaveMasID.Text.ToString()), Convert.ToInt16(cmbLeaveType.SelectedIndex + 1), (Convert.ToDecimal(lblSpecificLeaveBalance.Text.ToString()) - Convert.ToDecimal(txtActualLeaveDays.Text.ToString())));
                    }
                    else
                    {
                        employeeLeaveTRID = objLeaveTRList.InsertLeaveTransaction(Convert.ToInt16(lblEmpID.Text.ToString()), cmbLeaveType.SelectedIndex + 1, DateTime.Now, txtLeaveNote.Text.Trim(), Convert.ToDateTime(txtLeaveDateFrom.Text), Convert.ToDateTime(txtLeaveDateTo.Text), Convert.ToDecimal(txtActualLeaveDays.Text), cmbDuration.Text.ToString(), DateTime.Now, "Not yet Approved", DateTime.Now, "Not yet Rejected", Convert.ToInt16(lblEmpRepManID.Text.ToString()));
                        objLeaveTRList.UpdateSpecificLeaveTypeBalance(Convert.ToInt16(lblLeaveMasID.Text.ToString()), Convert.ToInt16(cmbLeaveType.SelectedIndex + 1), (Convert.ToDecimal(lblSpecificLeaveBalance.Text.ToString()) - Convert.ToDecimal(txtActualLeaveDays.Text.ToString())));
                    }
                }
                else
                {
                    employeeLeaveTRID = objLeaveTRList.CancelLeaveTransaction(Convert.ToInt16(lblCancelStatus.Text.ToString()), Convert.ToInt16(lblEmpID.Text.ToString()), "");
                    //objLeaveTRList.UpdateSpecificLeaveTypeBalance(Convert.ToInt16(lblLeaveMasID.Text.ToString()), Convert.ToInt16(cmbLeaveType.SelectedIndex + 1), (Convert.ToDecimal(lblSpecificLeaveBalance.Text.ToString()) + Convert.ToDecimal(txtActualLeaveDays.Text.ToString())));
                }
                if (employeeLeaveTRID > 0)
                {
                    //objLeaveTRList.UpdateEmployeeLeaveBalance(Convert.ToInt16(lblEmpID.Text.ToString()), Convert.ToDecimal(txtAvailableLeave.Text), Convert.ToDecimal(txtBalanceLeave.Text));
                    RefreshLeavesHistoryList();
                    MessageBox.Show("Details inserted successfully", "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show("Details not inserted successfully.\nPlease verify once again.", "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }
            else if (lblActionMode.Text == "modify")
            {
                strActionStatement = "LeaveMasterExistingUpdates";
                onlyChangedValues = AuditLogger.getUpdatedValues(_originalValues, updatedValues, false);

                if (lblCancelStatus.Text == "")
                {
                    if (cmbDuration.SelectedIndex == 0)
                    {
                        DateTime LeaveDate = Convert.ToDateTime(txtLeaveDateFrom.Text);
                        for (int iLeaveCounter = 1; iLeaveCounter <= Convert.ToInt16(txtActualLeaveDays.Text); iLeaveCounter++)
                        {
                            employeeLeaveTRID = objLeaveTRList.InsertLeaveTransaction(Convert.ToInt16(lblEmpID.Text.ToString()), cmbLeaveType.SelectedIndex + 1, DateTime.Now, txtLeaveNote.Text.Trim(), Convert.ToDateTime(LeaveDate.ToString("dd-MM-yyyy")), Convert.ToDateTime(LeaveDate.ToString("dd-MM-yyyy")), Convert.ToDecimal(1), cmbDuration.Text.ToString(), DateTime.Now, "Not yet Approved", DateTime.Now, "Not yet Rejected", Convert.ToInt16(lblEmpRepManID.Text.ToString()));
                            LeaveDate = Convert.ToDateTime(txtLeaveDateFrom.Text).AddDays(iLeaveCounter);
                            objLeaveTRList.UpdateSpecificLeaveTypeBalance(Convert.ToInt16(lblLeaveMasID.Text.ToString()), Convert.ToInt16(cmbLeaveType.SelectedIndex + 1), Convert.ToDecimal(txtActualLeaveDays.Text.ToString()));
                        }
                    }
                    else
                    {
                        employeeLeaveTRID = objLeaveTRList.InsertLeaveTransaction(Convert.ToInt16(lblEmpID.Text.ToString()), cmbLeaveType.SelectedIndex + 1, DateTime.Now, txtLeaveNote.Text.Trim(), Convert.ToDateTime(txtLeaveDateFrom.Text), Convert.ToDateTime(txtLeaveDateTo.Text), Convert.ToDecimal(txtActualLeaveDays.Text), cmbDuration.Text.ToString(), DateTime.Now, "Not yet Approved", DateTime.Now, "Not yet Rejected", Convert.ToInt16(lblEmpRepManID.Text.ToString()));
                        objLeaveTRList.UpdateSpecificLeaveTypeBalance(Convert.ToInt16(lblLeaveMasID.Text.ToString()), Convert.ToInt16(cmbLeaveType.SelectedIndex + 1), Convert.ToDecimal(txtActualLeaveDays.Text.ToString()));
                    }
                }
                else
                {
                    employeeLeaveTRID = objLeaveTRList.CancelLeaveTransaction(Convert.ToInt16(lblCancelStatus.Text.ToString()), Convert.ToInt16(lblEmpID.Text.ToString()), "");
                }

                if (employeeLeaveTRID > 0)
                {
                    //objLeaveTRList.UpdateEmployeeLeaveBalance(Convert.ToInt16(lblEmpID.Text.ToString()), Convert.ToDecimal(txtAvailableLeave.Text), Convert.ToDecimal(txtBalanceLeave.Text));
                    RefreshLeavesHistoryList();
                    MessageBox.Show("Details updated successfully", "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show("Details not inserted successfully.\nPlease verify once again.", "Staffsync", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            foreach (var changedValues in onlyChangedValues)
            {
                if (lblActionMode.Text == "add")
                    objAuditLog.InsertAuditLog(Convert.ToInt32(CurrentUser.EmpID.ToString()), Convert.ToInt32(lblEmpID.Text.ToString()), changedValues.ToString().Trim(), "Insert", ModelStaffSync.CurrentUser.EmpName, strActionStatement, Convert.ToInt32(objTempClientFinYearInfo.ClientID));
                else if (lblActionMode.Text == "modify")
                    objAuditLog.InsertAuditLog(Convert.ToInt32(CurrentUser.EmpID.ToString()), Convert.ToInt32(lblEmpID.Text.ToString()), changedValues.ToString().Trim(), "Update", ModelStaffSync.CurrentUser.EmpName, strActionStatement, Convert.ToInt32(objTempClientFinYearInfo.ClientID));
            }

            objTempCurrentlyLoggedInUserInfo = objLogin.GetUserRolesAndResponsibilitiesInfo(Convert.ToInt16(objTempCurrentlyLoggedInUserInfo.EmpID.ToString()));

            onSaveButtonClick();
            disableControls();
            clearControls();
            errValidator.Clear();
            this.Cursor = Cursors.Default;
        }

        public void onGenerateButtonClick()
        {
            lblActionMode.Text = "add";
            lblEmpID.Text = "";
            lblCancelStatus.Text = "";
            btnSearch.Enabled = true;
            btnGenerateDetails.Enabled = true;
            btnModifyDetails.Enabled = false;
            btnSaveDetails.Enabled = true;
            btnRemoveDetails.Enabled = false;
            btnCancel.Enabled = true;
        }

        public void onModifyButtonClick()
        {
            lblActionMode.Text = "modify";
            lblEmpID.Text = "";
            lblCancelStatus.Text = "";
            btnSearch.Enabled = true;
            btnGenerateDetails.Enabled = false;
            btnModifyDetails.Enabled = true;
            btnSaveDetails.Enabled = true;
            btnRemoveDetails.Enabled = false;
            btnCancel.Enabled = true;
        }

        public void onRemoveButtonClick()
        {
            lblActionMode.Text = "remove";
            lblEmpID.Text = "";
            lblCancelStatus.Text = "";
            btnSearch.Enabled = true;
            btnGenerateDetails.Enabled = false;
            btnModifyDetails.Enabled = false;
            btnSaveDetails.Enabled = false;
            btnRemoveDetails.Enabled = true;
            btnCancel.Enabled = true;
        }

        public void onSaveButtonClick()
        {
            lblActionMode.Text = "";
            lblEmpID.Text = "";
            lblCancelStatus.Text = "";
            btnSearch.Enabled = false;
            btnGenerateDetails.Enabled = true;
            btnModifyDetails.Enabled = true;
            btnSaveDetails.Enabled = false;
            btnRemoveDetails.Enabled = true;
            btnCancel.Enabled = true;
        }

        public void onCancelButtonClick()
        {
            lblActionMode.Text = "";
            lblEmpID.Text = "";
            lblCancelStatus.Text = "";
            btnSearch.Enabled = false;
            btnGenerateDetails.Enabled = true;
            btnModifyDetails.Enabled = true;
            btnSaveDetails.Enabled = false;
            btnRemoveDetails.Enabled = true;
            btnCancel.Enabled = true;
        }

        public void clearControls()
        {
            lnkViewAuditLog.Visible = false;
            lblEmpID.Text = "";
            lblCancelStatus.Text = "";
            lblLeaveMasID.Text = "";
            lblLeaveTRID.Text = "";
            lblSpecificLeaveBalance.Text = "";
            lblLeaveIsPaid.Text = "";
            lblEmpRepManID.Text = "";

            txtEmpCode.Text = "";
            txtEmployeeName.Text = "";
            picEmpPhoto.Image = null;

            lblCancelStatus.Text = "";

            txtAvailableLeave.Text = "";
            txtLeaveDateFrom.Text = DateTime.Now.ToString("dd-MM-yyyy");
            txtLeaveDateTo.Text = DateTime.Now.ToString("dd-MM-yyyy");
            txtActualLeaveDays.Text = "";
            txtBalanceLeave.Text = "";
            //txtLeaveNote.Text = "";

            cmbDesignation.DataSource = null;
            cmbDepartment.DataSource = null;
            cmbLeaveType.DataSource = null;
            cmbDuration.DataSource = null;

            lstLeaveTRList.Items.Clear();
        }

        public void enableControls()
        {
            txtEmpCode.Enabled = false;
            txtEmployeeName.Enabled = false;
            cmbDesignation.Enabled = false;
            cmbDepartment.Enabled = false;
            txtAvailableLeave.Enabled = false;
            txtActualLeaveDays.Enabled = false;
            txtBalanceLeave.Enabled = false;
            cmbLeaveType.Enabled = true;
            cmbDuration.Enabled = true;
            txtLeaveDateFrom.Enabled = true;
            txtLeaveDateTo.Enabled = true;
            txtLeaveNote.Enabled = true;
        }

        public void disableControls()
        {
            txtEmpCode.Enabled = false;
            txtEmployeeName.Enabled = false;
            cmbDesignation.Enabled = false;
            cmbDepartment.Enabled = false;
            txtAvailableLeave.Enabled = false;
            txtActualLeaveDays.Enabled = false;
            txtBalanceLeave.Enabled = false;
            cmbLeaveType.Enabled = false;
            cmbDuration.Enabled = false;
            txtLeaveDateFrom.Enabled = false;
            txtLeaveDateTo.Enabled = false;
            txtLeaveNote.Enabled = false;
        }

        private void btnSearch_Click(object sender, EventArgs e)
        {
            frmEmployeeList frmEmployeeList = new frmEmployeeList(this, "listEmployeeLeaveList");
            frmEmployeeList.ShowDialog();
        }

        public void SelectedEmployeeID(string SearchOptionSelectedForm, int selectedEmployeeID)
        {
            if (SearchOptionSelectedForm == "listEmployeeLeaveList")
            {
                lnkViewAuditLog.Visible = true; 
                lblEmpID.Text = selectedEmployeeID.ToString();
                EmployeeInfo objSelectedEmployeeInfo = objEmployeeMaster.GetSelectedEmployeeInfo(Convert.ToInt16(lblEmpID.Text));
                txtEmpCode.Text = objSelectedEmployeeInfo.EmpCode;
                txtEmployeeName.Text = objSelectedEmployeeInfo.EmpName;
                cmbDesignation.SelectedIndex = objSelectedEmployeeInfo.EmpDesignationID - 1;
                cmbDepartment.SelectedIndex = objSelectedEmployeeInfo.DepartmentID - 1;
                picEmpPhoto.Image = objImpageOperation.BytesToImage(objPhotoMas.getEmployeePhoto(Convert.ToInt16(lblEmpID.Text)).EmpPhoto);
                lblEmpRepManID.Text = objSelectedEmployeeInfo.EmpRepManID.ToString();

                txtAvailableLeave.Text = objLeaveTRList.getBalanceLeave(Convert.ToInt16(lblEmpID.Text)).ToString();
                lblLeaveMasID.Text = objLeaveTRList.getMaxLeaveMasID(Convert.ToInt16(lblEmpID.Text)).ToString();

                lblSpecificLeaveBalance.Text = objLeaveTRList.getSpecificLeaveTypeBalance(Convert.ToInt16(lblLeaveMasID.Text), Convert.ToInt16(cmbLeaveType.SelectedIndex + 1)).ToString();

                lblLeaveIsPaid.Text = "";
                if (objLeaveTRList.IsLeavePaidOrNot(Convert.ToInt16(cmbLeaveType.SelectedIndex + 1)) == true)
                    lblLeaveIsPaid.Text = "paid";
                else
                    lblLeaveIsPaid.Text = "lop";


                LeaveCalculation();

                RefreshLeavesHistoryList();

                if (lblEmpID.Text.Trim() == "")
                    return;

                lblSpecificLeaveBalance.Text = objLeaveTRList.getSpecificLeaveTypeBalance(Convert.ToInt16(lblLeaveMasID.Text), Convert.ToInt16(cmbLeaveType.SelectedIndex + 1)).ToString();

                _originalValues = AuditLogger.getOriginalValues(this);
            }
        }

        private void frmLeavesMaster_Load(object sender, EventArgs e)
        {
            FocusManager.EnableHighlighting = false;
            FocusManager.ShowNavigationError = true;
            FocusManager.Register(this);
            FocusManager.SetFocus(btnGenerateDetails);

            lblActionMode.Text = "";
            onCancelButtonClick();
            disableControls();
            clearControls();
            errValidator.Clear();
        }

        private void lstLeaveTRList_DoubleClick(object sender, EventArgs e)
        {
            DateTime dtLeaveAppliedDate = Convert.ToDateTime(lstLeaveTRList.SelectedItems[0].SubItems[2].Text.ToString());
        }

        private void txtLeaveDateTo_TextChanged(object sender, EventArgs e)
        {
            LeaveCalculation();
        }

        private void txtLeaveDateFrom_TextChanged(object sender, EventArgs e)
        {
            txtLeaveDateTo.Text = txtLeaveDateFrom.Text.ToString();
            LeaveCalculation();
        }

        private void cmbDuration_SelectedIndexChanged(object sender, EventArgs e)
        {
            LeaveCalculation();
        }

        private void LeaveCalculation()
        {

            if (lblEmpID.Text.Trim() == "")
                return;

            //txtLeaveDateFrom.Text = txtLeaveDateFrom.Text.ToString().Trim() == "-  -" ? DateTime.Now.ToString("dd-MM-yyyy") : DateTime.Now.ToString("dd-MM-yyyy");
            //txtLeaveDateTo.Text = txtLeaveDateTo.Text.ToString().Trim() == "-  -" ? DateTime.Now.ToString("dd-MM-yyyy") : txtLeaveDateTo.Text.ToString().Trim();
            DateTime dtFrom = IsDateTime(txtLeaveDateFrom.Text.ToString()) == true ? Convert.ToDateTime(txtLeaveDateFrom.Text.ToString()) : DateTime.Now;
            DateTime dtTo = IsDateTime(txtLeaveDateTo.Text.ToString()) == true ? Convert.ToDateTime(txtLeaveDateTo.Text.ToString()) : DateTime.Now;
            if (txtAvailableLeave.Text.ToString().Trim() != "" &&  IsDateTime(txtLeaveDateFrom.Text.ToString()) && IsDateTime(txtLeaveDateTo.Text.ToString()))
            {
                if (cmbDuration.SelectedIndex == 0)
                {
                    txtActualLeaveDays.Text = ((dtTo - dtFrom).TotalDays + 1).ToString();
                    txtBalanceLeave.Text = (Convert.ToDecimal(txtAvailableLeave.Text.ToString()) - Convert.ToDecimal((dtTo - dtFrom).TotalDays + 1)).ToString();
                }
                else
                {
                    txtActualLeaveDays.Text = (((dtTo - dtFrom).TotalDays + 1) / 2).ToString();
                    txtBalanceLeave.Text = (Convert.ToDecimal(txtAvailableLeave.Text.ToString()) - Convert.ToDecimal((dtTo - dtFrom).TotalDays + 1) / 2).ToString();
                }
            }
        }

        public bool IsDateTime(string dtValue)
        {
            Regex regex = new Regex(@"(((0|1)[0-9]|2[0-9]|3[0-1])\/(0[1-9]|1[0-2])\/((19|20)\d\d))$");

            //Verify whether date entered in dd/MM/yyyy format.
            bool isValid = regex.IsMatch(dtValue.Trim());

            bool validStatus = true;
            if (string.IsNullOrEmpty(dtValue))
                validStatus = false;

            DateTime dt;
            isValid = DateTime.TryParseExact(dtValue, "dd-MM-yyyy", new CultureInfo("en-GB"), DateTimeStyles.None, out dt);
            if (!isValid)
            {
                validStatus = false;
            }
            return validStatus;
        }

        private void RefreshLeavesHistoryList()
        {
            if (lblEmpID.Text.Trim() == "")
                return;

            lstLeaveTRList.Items.Clear();
            List<EmployeeLeaveTRList> objEmployeeLeaveTRList = objLeaveTRList.getEmployeeLeaveTRList(Convert.ToInt16(lblEmpID.Text));
            foreach (EmployeeLeaveTRList indEmployeeLeaveTRList in objEmployeeLeaveTRList)
            {
                string strLeaveStatus = "";
                if ((indEmployeeLeaveTRList.LeaveApprovalComments == "Not yet Approved" || indEmployeeLeaveTRList.LeaveApprovalComments == "Not yet Rejected") && indEmployeeLeaveTRList.Canceled == false)
                {
                    strLeaveStatus = "Pending";
                }
                else if ((indEmployeeLeaveTRList.LeaveApprovalComments == "Not yet Approved" || indEmployeeLeaveTRList.LeaveApprovalComments == "Not yet Rejected") && indEmployeeLeaveTRList.Canceled == true)
                {
                    strLeaveStatus = "Cancelled";
                }
                else if (indEmployeeLeaveTRList.LeaveApprovalComments.StartsWith("Approved"))
                {
                    strLeaveStatus = "Approved";
                    if (indEmployeeLeaveTRList.Canceled == true)
                        strLeaveStatus = indEmployeeLeaveTRList.LeaveApprovalComments;
                    else
                        strLeaveStatus = indEmployeeLeaveTRList.LeaveApprovalComments;
                }
                else if (indEmployeeLeaveTRList.LeaveRejectionComments.StartsWith("Rejected"))
                {
                    strLeaveStatus = "Rejected";
                    if (indEmployeeLeaveTRList.Canceled == true)
                        strLeaveStatus = indEmployeeLeaveTRList.LeaveRejectionComments;
                    else
                        strLeaveStatus = indEmployeeLeaveTRList.LeaveRejectionComments;
                }

                System.Windows.Forms.ListViewItem listViewItem1 = new System.Windows.Forms.ListViewItem(new string[] {
                    indEmployeeLeaveTRList.LeaveTRID.ToString(),
                    indEmployeeLeaveTRList.LeaveTypeTitle != null ? indEmployeeLeaveTRList.LeaveTypeTitle.ToString() : "",
                    indEmployeeLeaveTRList.ActualLeaveDateFrom != null ? Convert.ToDateTime(indEmployeeLeaveTRList.ActualLeaveDateFrom.ToString()).ToString("dd-MMM-yyyy") : "",
                    indEmployeeLeaveTRList.ActualLeaveDateTo != null ? Convert.ToDateTime(indEmployeeLeaveTRList.ActualLeaveDateTo.ToString()).ToString("dd-MMM-yyyy") : "",
                    indEmployeeLeaveTRList.LeaveDuration != null ? indEmployeeLeaveTRList.LeaveDuration.ToString() : "0.00",
                    indEmployeeLeaveTRList.LeaveComments.ToString(),
                    indEmployeeLeaveTRList.LeaveMode = indEmployeeLeaveTRList.LeaveMode.ToString(),
                    indEmployeeLeaveTRList.LeaveStatus = strLeaveStatus.ToString(),
                    Convert.ToBoolean(indEmployeeLeaveTRList.Canceled) == true ? "Cancelled" : "",
                    Convert.ToBoolean(indEmployeeLeaveTRList.Canceled) == true ? indEmployeeLeaveTRList.CanceledDate.ToString() : ""
                });

                lstLeaveTRList.Items.AddRange(new System.Windows.Forms.ListViewItem[] { listViewItem1 });
            }
            txtAvailableLeave.Text = objLeaveTRList.getBalanceLeave(Convert.ToInt16(lblEmpID.Text)).ToString();

            foreach (ListViewItem itemRow in this.lstLeaveTRList.Items)
            {
                if(itemRow.SubItems[7].Text.ToString().ToLower() == "cancelled")
                {
                    itemRow.BackColor = Color.LightGray;
                }
            }
        }

        private void lstLeaveTRList_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right)
                return;

            if (lblActionMode.Text == "add")
            {
                ListViewItem item = lstLeaveTRList.GetItemAt(e.X, e.Y);

                if (item == null)
                {
                    tlbCancelLeave.Visible = false;
                    return;
                }

                item.Selected = true;

                bool canCancel = item.SubItems[4].Text != "0" && item.SubItems[7].Text == "Pending";

                if (objTempCurrentlyLoggedInUserInfo.RoleTitle == "Global Administrator")
                    canCancel = true;


                tlbCancelLeave.Visible = canCancel;
                //if (lstLeaveTRList.SelectedItems[0].SubItems[4].Text.ToString() != "0" && (lstLeaveTRList.SelectedItems[0].SubItems[7].Text.ToString() != "Cancelled") && (lstLeaveTRList.SelectedItems[0].SubItems[7].Text.ToString() == "Pending"))
                //{
                //    if (e.Button == MouseButtons.Right)
                //    {
                //        tlbCancelLeave.Visible = true;
                //    }
                //}
                //else
                //    tlbCancelLeave.Visible = false;
            }
        }

        private void cmLeaveCancel_ItemClicked(object sender, ToolStripItemClickedEventArgs e)
        {
            lblCancelStatus.Text = lstLeaveTRList.SelectedItems[0].SubItems[0].Text.ToString();
            cmbLeaveType.Text = lstLeaveTRList.SelectedItems[0].SubItems[1].Text.ToString();
            cmbLeaveType.Enabled = false;
            txtLeaveDateFrom.Text = Convert.ToDateTime(lstLeaveTRList.SelectedItems[0].SubItems[2].Text.ToString()).ToString("dd-MM-yyyy");
            txtLeaveDateFrom.Enabled = false;
            txtLeaveDateTo.Text = Convert.ToDateTime(lstLeaveTRList.SelectedItems[0].SubItems[3].Text.ToString()).ToString("dd-MM-yyyy");
            txtLeaveDateTo.Enabled = false;
            txtActualLeaveDays.Text = lstLeaveTRList.SelectedItems[0].SubItems[4].Text.ToString();
            txtActualLeaveDays.Enabled = false;
            if (txtActualLeaveDays.Text.ToString().Trim() == "0.5")
                cmbDuration.SelectedIndex = 1;
            else
                cmbDuration.SelectedIndex = 0;
            cmbDuration.Enabled = false;
            txtLeaveNote.Text = lstLeaveTRList.SelectedItems[0].SubItems[5].Text.ToString() + " (Cancelling the Leave)";
        }


        private bool ValidateLeaveForm()
        {
            errValidator.Clear();
            bool isValid = true;

            // Employee must be selected
            if (string.IsNullOrWhiteSpace(lblEmpID.Text))
            {
                errValidator.SetError(txtEmpCode, "Please select an employee.");
                isValid = false;
            }

            // Leave type must be selected
            if (cmbLeaveType.SelectedIndex < 0)
            {
                errValidator.SetError(cmbLeaveType, "Please select a leave type.");
                isValid = false;
            }

            // Leave date from must be valid
            DateTime leaveFromDate;
            if (string.IsNullOrWhiteSpace(txtLeaveDateFrom.Text) || !IsDateTime(txtLeaveDateFrom.Text))
            {
                errValidator.SetError(txtLeaveDateFrom, "Enter a valid 'Leave From' date (dd-MM-yyyy).");
                isValid = false;
            }
            else if (!DateTime.TryParseExact(txtLeaveDateFrom.Text, "dd-MM-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out leaveFromDate))
            {
                errValidator.SetError(txtLeaveDateFrom, "Enter a valid 'Leave From' date (dd-MM-yyyy).");
                isValid = false;
            }
            else if (leaveFromDate.Date < DateTime.Now.Date && chkAllowBackDate.Checked == false)
            {
                errValidator.SetError(txtLeaveDateFrom, "'Leave From' date cannot be in the past.");
                isValid = false;
            }

            // Leave date to must be valid
            //DateTime leaveToDate;
            //if (string.IsNullOrWhiteSpace(txtLeaveDateTo.Text) || !IsDateTime(txtLeaveDateTo.Text))
            //{
            //    errValidator.SetError(txtLeaveDateTo, "Enter a valid 'Leave To' date (dd-MM-yyyy).");
            //    isValid = false;
            //}
            //else if (!DateTime.TryParseExact(txtLeaveDateTo.Text, "dd-MM-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out leaveToDate))
            //{
            //    errValidator.SetError(txtLeaveDateTo, "Enter a valid 'Leave To' date (dd-MM-yyyy).");
            //    isValid = false;
            //}
            //else if (leaveToDate.Date < DateTime.Now.Date)
            //{
            //    errValidator.SetError(txtLeaveDateTo, "'Leave To' date cannot be in the past.");
            //    isValid = false;
            //}

            if (lblLeaveIsPaid.Text == "paid")
            {
                if (string.IsNullOrWhiteSpace(lblSpecificLeaveBalance.Text) || !decimal.TryParse(lblSpecificLeaveBalance.Text, out decimal leaveBalance) || leaveBalance == 0 && (lblCancelStatus.Text.ToString() == ""))
                {
                    errValidator.SetError(cmbLeaveType, cmbLeaveType.Text + " : Zero leaves available.");
                    isValid = false;
                }
            }

            if (string.IsNullOrWhiteSpace(txtActualLeaveDays.Text) || !decimal.TryParse(txtActualLeaveDays.Text, out decimal leaveDays) || leaveDays <= 0)
            {
                errValidator.SetError(txtActualLeaveDays, "Enter a valid number of leave days.");
                isValid = false;
            }

            if(lblCancelStatus.Text != "")
            {
                errValidator.Clear();
                isValid = true;
            }

            return isValid;
        }

        private void cmbLeaveType_SelectedIndexChanged(object sender, EventArgs e)
        {            
            if(lblEmpID.Text.Trim() == "")
                return;

            lblSpecificLeaveBalance.Text = objLeaveTRList.getSpecificLeaveTypeBalance(Convert.ToInt16(lblLeaveMasID.Text), Convert.ToInt16(cmbLeaveType.SelectedIndex + 1)).ToString();

            lblLeaveIsPaid.Text = "";
            if (objLeaveTRList.IsLeavePaidOrNot(Convert.ToInt16(cmbLeaveType.SelectedIndex + 1)) == true)
                lblLeaveIsPaid.Text = "paid";
            else
                lblLeaveIsPaid.Text = "lop";
        }

        private void picViewLeaves_Click(object sender, EventArgs e)
        {
            if (lblEmpID.Text.Trim() == "")
                return;

            frmViewLeavesOutstanding frmViewLeavesOutstanding = new frmViewLeavesOutstanding(Convert.ToInt16(lblEmpID.Text.ToString()), Convert.ToInt16(lblLeaveMasID.Text.ToString()));
            frmViewLeavesOutstanding.ShowDialog(this);
        }

        //private void LeaveEntitlementTableFormat()
        //{
        //    dtgLeaveEntitlement.Columns["LeaveEntmtID"].Visible = false;
        //    dtgLeaveEntitlement.Columns["EmpID"].Visible = false;
        //    dtgLeaveEntitlement.Columns["EmpID"].ReadOnly = true;
        //    dtgLeaveEntitlement.Columns["LeaveMasID"].Visible = false;
        //    dtgLeaveEntitlement.Columns["LeaveMasID"].ReadOnly = true;
        //    dtgLeaveEntitlement.Columns["LeaveTypeID"].Visible = false;
        //    dtgLeaveEntitlement.Columns["LeaveTypeID"].ReadOnly = true;
        //    dtgLeaveEntitlement.Columns["LeaveTypeTitle"].ReadOnly = true;
        //    dtgLeaveEntitlement.Columns["LeaveTypeTitle"].Width = 350;

        //    dtgLeaveEntitlement.Columns["TotalLeaves"].Width = 135;
        //    dtgLeaveEntitlement.Columns["TotalLeaves"].ReadOnly = false;
        //    dtgLeaveEntitlement.Columns["TotalLeaves"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; //Allowences
        //    dtgLeaveEntitlement.Columns["TotalLeaves"].DefaultCellStyle.Format = "c2";

        //    dtgLeaveEntitlement.Columns["BalanceLeaves"].Width = 135;
        //    dtgLeaveEntitlement.Columns["BalanceLeaves"].ReadOnly = true;
        //    dtgLeaveEntitlement.Columns["BalanceLeaves"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; //Allowences
        //    dtgLeaveEntitlement.Columns["BalanceLeaves"].DefaultCellStyle.Format = "c2";
        //    dtgLeaveEntitlement.Columns["OrderID"].Visible = false;
        //}

        private void btnCloseHDRGroup_Click(object sender, EventArgs e)
        {
            //hdrGroup.Visible = false;
        }

        private void tlbCancelLeave_Click(object sender, EventArgs e)
        {
            //MessageBox.Show("XYZ");
        }

        private void frmLeavesMaster_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                if (lblActionMode.Text != "")
                {
                    if (MessageBox.Show("Changes will be discarded. \nAre you sure to continue", "Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
                    {
                        return;
                    }
                }
                objDashboard.lblDashboardTitle.Text = "Dashboard";
                objDashboard.sptrDashboardContainer.Visible = true;
                objDashboard.grpDashboardDateRange.Visible = true;
                objDashboard.refreshDashboardCharts();
                this.Close();
            }
            else if (e.Control && e.KeyCode == Keys.N)
            {
                e.SuppressKeyPress = true;
                btnGenerateDetails_Click(sender, e);
            }
            else if (e.Control && e.KeyCode == Keys.E)
            {
                e.SuppressKeyPress = true;
                btnModifyDetails_Click(sender, e);
            }
            else if (e.Control && e.KeyCode == Keys.D)
            {
                e.SuppressKeyPress = true;
                btnRemoveDetails_Click(sender, e);
            }
            else if (e.Control && e.KeyCode == Keys.S)
            {
                e.SuppressKeyPress = true;
                btnSaveDetails_Click(sender, e);
            }
            else if (e.Control && e.KeyCode == Keys.X)
            {
                e.SuppressKeyPress = true;
                btnCancel_Click(sender, e);
            }
            else if (e.Control && e.KeyCode == Keys.Z)
            {
                e.SuppressKeyPress = true;
                btnCloseMe_Click(sender, e);
            }
        }

        private void btnRemoveDetails_Click_1(object sender, EventArgs e)
        {

        }

        private void btnAttCalender_Click(object sender, EventArgs e)
        {
            if (lblEmpID.Text.Trim() == "")
            {
                MessageBox.Show("Please select an Employee to continue", "Information", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                return;
            }

            frmIndEmpAttendanceCalender frmIndEmpAttendanceCalender = new frmIndEmpAttendanceCalender(objTempCurrentlyLoggedInUserInfo, objTempClientFinYearInfo, Convert.ToInt16(lblEmpID.Text.ToString()), Convert.ToDateTime(txtLeaveDateFrom.Text.ToString()));
            frmIndEmpAttendanceCalender.ShowDialog();
        }

        private void lnkViewAuditLog_LinkClicked(object sender, EventArgs e)
        {
            frmAuditLogStatements objAuditLogStatements = new frmAuditLogStatements(Convert.ToInt32(lblLeaveMasID.Text.ToString()), "LeaveMasterInformation", "Leave Master Information", Convert.ToInt32(objTempClientFinYearInfo.ClientID));
            objAuditLogStatements.ShowDialog(this);
        }
    }
}

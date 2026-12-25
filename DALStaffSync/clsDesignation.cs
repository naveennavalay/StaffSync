using ModelStaffSync;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Linq;
using System.Text;

namespace DALStaffSync
{
    public class clsDesignation
    {

        dbStaffSync.clsDesignation objDesignation = new dbStaffSync.clsDesignation();

        public List<DesignationModel> GetDesignationList()
        {
            return objDesignation.GetDesignationList();
        }

        // Includes active and inactive records while excluding soft-deleted records.
        // Used by the Master Data Management Designation List page.
        public List<DesignationModel> GetAllDesignationList()
        {
            return objDesignation.GetAllDesignationList();
        }

        public List<DesignationModel> GetDesignationList(string filterText)
        {
            return objDesignation.GetDesignationList(filterText);
        }

        public string GetDesignationByID(int DesignationID)
        {
            string selectedDesignationTitle = "";
            
            selectedDesignationTitle = objDesignation.GetDesignationByID(DesignationID);

            return selectedDesignationTitle;
        }

        public int GetDesignationByTitle(string DesignationTitle)
        {
            int selectedDesignationID = 0;
            
            selectedDesignationID = objDesignation.GetDesignationByTitle(DesignationTitle);

            return selectedDesignationID;
        }

        public int InsertDesignation(string txtDesignationCode, string txtDesignationTitle, string txtDesignationInitial, bool IsActive, bool IsDeleted)
        {
            int affectedRows = 0;
            
            affectedRows = objDesignation.InsertDesignation(txtDesignationCode, txtDesignationTitle, txtDesignationInitial, IsActive, IsDeleted);

            return affectedRows;
        }

        public int UpdateDesignation(int txtDesignationID, string txtDesignationCode, string txtDesignationTitle, string txtDesignationInitial, bool IsActive, bool IsDeleted)
        {
            int affectedRows = 0;
            
            affectedRows = objDesignation.UpdateDesignation(txtDesignationID, txtDesignationCode, txtDesignationTitle, txtDesignationInitial, IsActive, IsDeleted);

            return affectedRows;
        }

        public int DeleteDesignation(int txtDesignationID)
        {
            int affectedRows = 0;
           
            affectedRows = objDesignation.DeleteDesignation(txtDesignationID);

            return affectedRows;
        }
    }
}

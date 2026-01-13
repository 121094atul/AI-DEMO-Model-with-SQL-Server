using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PMSAI.WEB.Models
{


    [Table("ProjectHeaders")]
    public class ProjectHeader
    {
        [Key]
        public int Id { get; set; }
        public string ProjectPrefix { get; set; }
        public string ProjectCode { get; set; }
        public string ProjectName { get; set; }
        public string Description { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int NoofResources { get; set; }
        public decimal Cost { get; set; }
        public int DepartmentId { get; set; }
        public int OrganizationId { get; set; }
        public int? IsClosed { get; set; }
        public string ClosureRemark { get; set; }
        public DateTime CreatedDate { get; set; }
        public string CRByName { get; set; }
        public string CRByEmail { get; set; }
        public int IsActive { get; set; }
    }

    [Table("AspNetUsers")]
    public class AspNetUser
    {
        [Key]
        public int Id { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Email { get; set; }
        public string UserName { get; set; }
        public string PhoneNumber { get; set; }
        public int DepartmentId { get; set; }
        public int OrganizationId { get; set; }
        public int IsActive { get; set; }
        public int createdDate { get; set; }

        [NotMapped]
        public string FullName => $"{FirstName} {LastName}";
    }

    [Table("TaskHeaders")]
    public class TaskHeader
    {
        [Key]
        public int Id { get; set; }
        public string TaskName { get; set; }
        public string Description { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int ProjectHeaderId { get; set; }
        public int AssignUserId { get; set; }
        public bool IsClosed { get; set; }
        public int IsActive { get; set; }
    }

    [Table("SubTasks")]
    public class SubTask
    {
        [Key]
        public int Id { get; set; }
        public string SubTaskName { get; set; }
        public string Description { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int TaskId { get; set; }
        public int AssignUserId { get; set; }
        public bool IsClosed { get; set; }
        public int IsActive { get; set; }
    }

    [Table("TimeSheets")]
    public class TimeSheet
    {
        [Key]
        public int Id { get; set; }
        public int Type { get; set; }
        public int TaskSubtaskId { get; set; }
        public int ProjectId { get; set; }
        public int UserId { get; set; }
        public string Monday { get; set; }
        public string Tuesday { get; set; }
        public string Wednesday { get; set; }
        public string Thursday { get; set; }
        public string Friday { get; set; }
        public string Saturday { get; set; }
        public string Sunday { get; set; }
        public int WeekNumber { get; set; }
        public DateTime CreatedDate { get; set; }
    }

    [Table("UserTimeSheetHeaders")]
    public class UserTimeSheetHeader
    {
        [Key]
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public int UserId { get; set; }
        public int TaskId { get; set; }
        public int SubTaskId { get; set; }
        public int StatusId { get; set; }
        public string Remark { get; set; }
        public DateTime CreatedDate { get; set; }
        public bool IsClosed { get; set; }
    }

    [Table("Hil_ProjectCRRequests")]
    public class ProjectCRRequest
    {
        [Key]
        public long Id { get; set; }
        public string ProjectNo { get; set; }
        public long ProjectId { get; set; }
        public string DepartmentKeyPerson { get; set; }
        public int DepartmentId { get; set; }
        public DateTime? RequestSubmissionDate { get; set; }
        public DateTime? ITApprovalDate { get; set; }
        public DateTime? ProjectStartDate { get; set; }
        public DateTime? ProjectCompletionDate { get; set; }
        public int? TotalActualWorkingDaysForCompletion { get; set; }
        public int? NoOfPersonInvolveForDevelopment { get; set; }
        public int? TotalHoursForCompletion { get; set; }
        public string Source { get; set; }
        public string RiskCategory { get; set; }
        public string PostBenefit { get; set; }
        public decimal? AnyExpensesIncurred { get; set; }
        public bool? ConsiderInEMC { get; set; }
        public bool? IsConcernDepartmentResourceApproved { get; set; }
        public bool? IsConcernDepartmentHODApproved { get; set; }
        public bool? IsProjectManagerApproved { get; set; }
        public bool? IsITDepartmentHODApproved { get; set; }
        public bool? IsCRClosed { get; set; }
        public bool IsActive { get; set; }
    }

    [Table("HIL_ProjectCRRequests_TaskMaster")]
    public class CRTaskMaster
    {
        [Key]
        public long Id { get; set; }
        public long ProjectCRRequestsId { get; set; }
        public string TaskBriefDescription { get; set; }
        public bool IsActive { get; set; }
    }

    [Table("HIL_ProjectCRRequests_SubTaskMasterDetails")]
    public class CRSubTaskMaster
    {
        [Key]
        public long Id { get; set; }
        public long TaskMasterId { get; set; }
        public string SubTaskBriefDescription { get; set; }
        public bool IsActive { get; set; }
    }

    [Table("Departments")]
    public class Department
    {
        [Key]
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public int OrganizationId { get; set; }
        public int IsActive { get; set; }
    }

    [Table("Organizations")]
    public class Organization
    {
        [Key]
        public int Id { get; set; }
        public string OrganizationCode { get; set; }
        public string OrganizationName { get; set; }
        public string Description { get; set; }
        public int IsActive { get; set; }
    }

    [Table("Statuses")]
    public class Status
    {
        [Key]
        public int Id { get; set; }
        public string StatusName { get; set; }
        public int IsActive { get; set; }
        public int Type { get; set; }
    }

    [Table("ProjectResources")]
    public class ProjectResource
    {
        public int UserId { get; set; }
        public int ProjectHeaderId { get; set; }
        public int IsActive { get; set; }
        public bool IsClosed { get; set; }
        public DateTime CreatedDate { get; set; }
    }

    [Table("Activities")]
    public class Activity
    {
        [Key]
        public int Id { get; set; }
        public string ActivityName { get; set; }
        public string Description { get; set; }
        public int IsActive { get; set; }
        public int DepartmentId { get; set; }
        public int OrganizationId { get; set; }
    }

    [Table("ProjectActivities")]
    public class ProjectActivity
    {
        [Key]
        public int Id { get; set; }
        public int ActivityId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int ProjectHeaderId { get; set; }
        public bool IsClosed { get; set; }
    }

    // Additional Models for Views
    public class UserTaskCount
    {
        public int UserId { get; set; }
        public string UserName { get; set; }
        public string FullName { get; set; }
        public int TaskCount { get; set; }
        public int SubTaskCount { get; set; }
    }

    public class UserTimeSheetSummary
    {
        public int UserId { get; set; }
        public string UserName { get; set; }
        public string FullName { get; set; }
        public int TotalTimeSheets { get; set; }
        public int TotalHours { get; set; }
    }

    public class CRDetails
    {
        public long CRId { get; set; }
        public string ProjectNo { get; set; }
        public string DepartmentKeyPerson { get; set; }
        public int TaskCount { get; set; }
        public int SubTaskCount { get; set; }
        public string Status { get; set; }
    }

    public class ProjectResourceDetails
    {
        public int ProjectId { get; set; }
        public string ProjectName { get; set; }
        public int UserId { get; set; }
        public string UserName { get; set; }
        public string FullName { get; set; }
        public int TaskCount { get; set; }
        public int TimeSheetCount { get; set; }
    }



    [Table("UserTimeSheetDetails")]
    public class UserTimeSheetDetail
    {
        [Key]
        public int Id { get; set; }
        public int UserTimeSheetHeaderId { get; set; }
        public DateTime DayDate { get; set; }
        public string HoursWorked { get; set; }
        public int WeekNumber { get; set; }
        public DateTime CreatedDate { get; set; }
        public bool IsClosed { get; set; }
    }



    [Table("AspNetRoles")]
    public class AspNetRole
    {
        [Key]
        public int Id { get; set; }
        public string Name { get; set; }
        public string NormalizedName { get; set; }
    }

    [Table("AspNetUserRoles")]
    public class AspNetUserRole
    {
        public int UserId { get; set; }
        public int RoleId { get; set; }
    }

    // User Details Model with Role Information
    public class UserWithRole
    {
        public int Id { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Email { get; set; }
        public string UserName { get; set; }
        public string PhoneNumber { get; set; }
        public int DepartmentId { get; set; }
        public int OrganizationId { get; set; }
        public int IsActive { get; set; }
        public DateTime Created { get; set; }
        public string RoleName { get; set; }
        public string FullName => $"{FirstName} {LastName}";
    }

    // Timesheet Details Model
    public class TimeSheetDetail
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string UserName { get; set; }
        public string FullName { get; set; }
        public int ProjectId { get; set; }
        public string ProjectName { get; set; }
        public string ProjectCode { get; set; }
        public string Monday { get; set; }
        public string Tuesday { get; set; }
        public string Wednesday { get; set; }
        public string Thursday { get; set; }
        public string Friday { get; set; }
        public string Saturday { get; set; }
        public string Sunday { get; set; }
        public int WeekNumber { get; set; }
        public DateTime CreatedDate { get; set; }
        public decimal TotalHours
        {
            get
            {
                decimal total = 0;
                decimal.TryParse(Monday, out var mon);
                decimal.TryParse(Tuesday, out var tue);
                decimal.TryParse(Wednesday, out var wed);
                decimal.TryParse(Thursday, out var thu);
                decimal.TryParse(Friday, out var fri);
                decimal.TryParse(Saturday, out var sat);
                decimal.TryParse(Sunday, out var sun);

                return mon + tue + wed + thu + fri + sat + sun;
            }
        }
    }

    // User Task Summary Model
    public class UserTaskSummary
    {
        public int UserId { get; set; }
        public string UserName { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public int TotalTasks { get; set; }
        public int TotalSubTasks { get; set; }
        public int TotalTimeSheets { get; set; }
        public decimal TotalHours { get; set; }
        public int TotalProjects { get; set; }
        public string RoleName { get; set; }
    }

    // Project Assignment Model
    public class ProjectAssignment
    {
        public int ProjectId { get; set; }
        public string ProjectCode { get; set; }
        public string ProjectName { get; set; }
        public int UserId { get; set; }
        public string UserName { get; set; }
        public string FullName { get; set; }
        public DateTime ProjectStartDate { get; set; }
        public DateTime ProjectEndDate { get; set; }
        public int TaskCount { get; set; }
        public int TimeSheetCount { get; set; }
    }

}
using PMSAI.WEB.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PMSAI.WEB.Services
{
    public interface IPMSAIService
    {
        // Main query processing
        Task<string> ProcessQueryAsync(string userQuery);

        // Data retrieval methods
       // Task<List<ProjectHeader>> GetAllProjectsAsync();
       // Task<List<AspNetUser>> GetAllUsersAsync();
        Task<List<TaskHeader>> GetTasksByUserAsync(int userId);
        Task<List<SubTask>> GetSubTasksByTaskAsync(int taskId);
       // Task<List<TimeSheet>> GetTimeSheetsByUserAsync(int userId);
        Task<List<ProjectCRRequest>> GetAllCRsAsync();
        Task<List<CRTaskMaster>> GetCRTasksAsync(long crId);
        Task<List<CRSubTaskMaster>> GetCRSubTasksAsync(long taskId);

        // Summary methods
        Task<List<UserTaskCount>> GetUserTaskCountsAsync();
        Task<List<UserTimeSheetSummary>> GetUserTimeSheetSummariesAsync();
        Task<List<CRDetails>> GetCRDetailsAsync();
        Task<List<ProjectResourceDetails>> GetProjectResourceDetailsAsync();

        // NEW METHODS TO ADD
        Task<List<UserTaskSummary>> GetAllUserSummariesAsync();
        Task<List<TimeSheetDetail>> GetUserTimeSheetDetailsAsync(int userId);
        

        // Count methods
        Task<int> GetTotalProjectsCountAsync();
        Task<int> GetTotalUsersCountAsync();
        Task<int> GetTotalTasksCountAsync();
        Task<int> GetTotalCRsCountAsync();
        Task<int> GetTotalTimeSheetsCountAsync();

        // Search methods
        Task<List<ProjectHeader>> SearchProjectsAsync(string keyword);
        Task<List<AspNetUser>> SearchUsersAsync(string keyword);
    }
}
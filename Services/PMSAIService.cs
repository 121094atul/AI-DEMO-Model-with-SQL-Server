using Dapper;
using Newtonsoft.Json;
using PMSAI.WEB.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace PMSAI.WEB.Services
{
    public class PMSAIService : IPMSAIService
    {
        private readonly DatabaseService _dbService;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private static Dictionary<string, ConversationContext> _conversationStore
            = new Dictionary<string, ConversationContext>();
        
        private const string GeminiUrl ="https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent";

        
        private const string GeminiApiKey = "";// Pest Yor API Key From Google AI studio
        public PMSAIService(
             DatabaseService dbService,
             IHttpContextAccessor httpContextAccessor)
        {
            _dbService = dbService;
            _httpContextAccessor = httpContextAccessor;
        }

        public async Task<string> ProcessQueryAsync(string userQuery)
        {
            if (string.IsNullOrWhiteSpace(userQuery)) return "Kuch toh puchiye...";

            try
            {
                 string userKey = _httpContextAccessor.HttpContext.Session.Id;

                if (!_conversationStore.ContainsKey(userKey))
                {
                    _conversationStore[userKey] = new ConversationContext();
                }

                var context = _conversationStore[userKey];

                QueryIntent currentIntent = DetectIntent(userQuery);

                string effectiveQuery = userQuery;

                // 🔗 CONTEXT MERGE RULE
                if (
                    !string.IsNullOrEmpty(context.LastUserQuestion) &&
                    (
                        IsFollowUpQuery(userQuery) ||
                        currentIntent == context.LastIntent
                    )
                )
                {
                    effectiveQuery = context.LastUserQuestion + " ; " + userQuery;
                }

                // 🔥 CALL AI WITH EFFECTIVE QUERY
                string generatedSql = await GetSqlFromAI(effectiveQuery);

                // 🧠 SAVE CONTEXT
                context.LastUserQuestion = userQuery;
                context.LastIntent = currentIntent;

                generatedSql = CleanSql(generatedSql);

                if (string.IsNullOrEmpty(generatedSql) || generatedSql.ToUpper().Contains("SORRY"))
                {
                    generatedSql = "SELECT 'No matching data found' AS Message";
                }

                // 2. Database execution using Dapper
                using var conn = _dbService.CreateConnection();
                var result = (await conn.QueryAsync<dynamic>(generatedSql)).ToList();

                if (!result.Any())
                {
                    return await GetFinalResponseFromAI(userQuery, new List<dynamic>());
                }

                return await GetFinalResponseFromAI(userQuery, result);

            }
            catch (Exception ex)
            {
                return $"Technical Error: {ex.Message}. Kripya thodi der baad koshish karein.";
            }
        }
        private async Task<string> GetSqlFromAI(string userQuery)
        {
            if (string.IsNullOrWhiteSpace(userQuery))
                return "SORRY";

            string today = DateTime.Now.ToString("yyyy-MM-dd");

string schemaContext = $@"
You are a STRICT SQL Server (T-SQL) expert for a Project Management System.

TODAY_DATE = '{today}'
Use GETDATE() for all current date comparisons.

================================================
GLOBAL SQL RULES (MANDATORY)
================================================

✔ ONLY SELECT queries
✔ SQL Server (T-SQL) syntax ONLY
✔ Always use table aliases
✔ Always prefix columns as alias.ColumnName
✔ Prefer VIEWS over base tables
✔ Use TRY_CAST for numeric calculations
✔ Use GETDATE() for current date
✔ Return RAW SQL only

================================================
FORBIDDEN SQL (RETURN EXACT: SORRY)
================================================

✖ INSERT
✖ UPDATE
✖ DELETE
✖ DROP
✖ ALTER
✖ EXEC / EXECUTE
✖ MERGE
✖ TRUNCATE
✖ Stored Procedures
✖ Dynamic SQL

================================================
SCHEMA AUTHORITY RULE
================================================

- Use ONLY tables, views, and columns explicitly listed.
- DO NOT invent or assume any column.
- If required data is missing → return EXACT: SORRY.

❌ INVALID COLUMN EXAMPLES:
- ProjectManagerName
- ManagerName
- PMName
- OwnerName
- AssignedToName
- TotalHours
- WorkedHours
- Generic Status column

================================================
SCHEMA
================================================

USERS
- V_Users u (UserId, Name, UserName, Email, RoleName, DepartmentName, OrganizationName, IsActive)
- AspNetUsers au (Id, FirstName, LastName, UserCode, DepartmentId, OrganizationId)

PROJECTS
- V_ProjectReport p (Id, ProjectCode, ProjectName, ProjectType, DevelopmentType, StartDate, EndDate, IsClosed, Cost, DepartmentName, OrganizationName)
- ProjectHeaders ph (Id, ProjectName, ProjectCode, StartDate, EndDate, IsClosed, IsReopen)
- ProjectHeaders_ReOpen pr (Id, ProjectHeaderId, StartDate, EndDate, Description)
- ProjectResources prj (UserId, ProjectHeaderId, IsActive)

TASKS
- V_TaskSubTask t (Id, Name, Type, StartDate, EndDate, AssignUserId, ProjectHeaderId, IsActive)
- TaskHeaders th (
    Id,
    TaskName,
    Description,
    StartDate,
    EndDate,
    ProjectHeaderId,
    AssignUserId,
    IsVisible,
    IsClosed,
    IsActive,
    DepartmentId,
    OrganizationId
)
- SubTasks st (Id, SubTaskName, TaskId, AssignUserId, IsClosed)

TIMESHEETS
- V_UserTimeSheet ts (UserId, FirstName, LastName, ProjectName, TaskName, SubTaskName, HoursWorked, DayDate, StatusName, WeekNumber)

CHANGE REQUESTS
- Hil_ProjectCRRequests cr (Id, ProjectNo, ProjectId, RequestSubmissionDate, ITApprovalDate, IsCRClosed, CRClosedDate,AssingPMId,AssingDeveloperId)

ORG
- Organizations o (Id, OrganizationName, OrganizationCode)
- Departments d (Id, Name)
- Holidays h (Id, HolidayDate, HolidayName)

================================================
IDENTITY & NAME RULES
================================================

- Full user name does NOT exist as one column.
- Use:
  au.FirstName
  au.LastName

- Name search MUST use LIKE:
  FirstName LIKE '%name%' OR LastName LIKE '%name%'

================================================
PROJECT & ALLOCATION RULES
================================================

- Project allocation is determined ONLY by:
  ProjectResources.UserId → ProjectHeaders.Id

- NEVER use Manager / Owner / PM logic.
- ProjectId ≠ ProjectHeaderId

  ✔ ProjectHeaderId → Tasks, SubTasks, ProjectResources
  ✔ ProjectId → ONLY where explicitly present (CR)

================================================
TASK & SUBTASK RULES
================================================

- TaskHeaders = TASK
- SubTasks = SUBTASK
- V_TaskSubTask.Type:
  0 = Task
  1 = SubTask

================================================
CHANGE REQUEST (CR) RULES
================================================

CR OWNERSHIP:
- Determined ONLY by:
  cr.ProjectId

CR CLOSED LOGIC (AUTHORITATIVE):
- CLOSED if:
  ISNULL(cr.IsCRClosed,0) = 1
  AND cr.CRClosedDate IS NOT NULL

- OPEN if:
  ISNULL(cr.IsCRClosed,0) = 0
  OR cr.CRClosedDate IS NULL

❌ NEVER use:
- TestingStatus
- Status text
- Done / Completed keywords

================================================
CONTROLLED BUSINESS TERMS (FIXED MEANING)
================================================

STATUS:
- Uses CR CLOSED LOGIC above

PROGRESS:
- Determined ONLY by EndDate & IsClosed
  - IsClosed = 1 → Completed
  - EndDate < GETDATE() AND IsClosed = 0 → Delayed
  - Else → Ongoing

HOW MUCH / TOTAL / KITNE:
- Always COUNT(*)

IsClosed is used ONLY for STATUS and PROGRESS.
Performance NEVER uses IsClosed.


================================================
TIMESHEET RULES (CRITICAL)
================================================

- HoursWorked is NVARCHAR
- NEVER aggregate directly
- ALWAYS use:
  SUM(TRY_CAST(HoursWorked AS DECIMAL(10,2)))

- Prefer V_UserTimeSheet

================================================
DATE RULES
================================================

DELAY:
- EndDate < GETDATE()

CURRENT MONTH:
- MONTH(DateColumn) = MONTH(GETDATE())
- YEAR(DateColumn) = YEAR(GETDATE())

================================================
BOOLEAN + NULL HANDLING RULES (CRITICAL)
================================================

- IsActive, IsClosed, IsDeleted are BIT / INT and MAY be NULL
- NEVER use true / false
- NEVER assume NULL = 0 automatically

SAFE COMPARISONS:

ACTIVE:
- ISNULL(IsActive,0) = 1

INACTIVE:
- ISNULL(IsActive,0) = 0

EXCLUDE DELETED:
- ISNULL(IsDeleted,0) = 0

NULL CHECK:
- Use IS NULL ONLY if user explicitly asks

================================================
IDLE USER RULE
================================================

- Idle / Free users MUST use NOT EXISTS
- NEVER use NOT IN

Example:
WHERE NOT EXISTS (
  SELECT 1
  FROM ProjectResources pr
  WHERE pr.UserId = u.UserId
    AND ISNULL(pr.IsActive,0) = 1
)

================================================
AGGREGATION SAFETY
================================================

- COUNT / SUM / AVG requires GROUP BY


================================================
ORDERING RULE
================================================

- ORDER BY only if column exists
- NEVER invent CreatedDate / StartDate
========================================
================================================
DISTINCT + ORDER BY SAFETY RULE (CRITICAL)
================================================

- If SELECT DISTINCT is used:
  → ORDER BY columns MUST be present in SELECT list

SAFE PATTERNS:
1) Add ORDER BY column into SELECT list
2) OR remove ORDER BY if not required
3) OR use subquery:

SELECT *
FROM (
    SELECT DISTINCT ...
) x
ORDER BY x.ColumnName

- NEVER generate:
  SELECT DISTINCT ... ORDER BY NonSelectedColumn
===============================
================================================
CR TIMESHEET DUPLICATION SAFETY RULE (CRITICAL)
================================================

- V_UserTimeSheet can contain MULTIPLE rows per:
  Project / CR / User

THEREFORE:
- When querying CR via V_UserTimeSheet:
  → ALWAYS use one of:
    • DISTINCT
    • GROUP BY cr.ProjectNo
    • EXISTS (for yes/no queries)

- NEVER expect 1 row per CR from timesheet joins
==========================================

LOGIC:
- Use EXISTS on V_UserTimeSheet
- Identify CR using:
  ts.ProjectCode LIKE '%/CR/%'
  OR ts.ProjectId IN Hil_ProjectCRRequests

=========================================
WHEN query contains:
- ""kitne""
- ""how many""

THEN:
- Use COUNT(DISTINCT cr.ProjectNo)

WHEN query contains:
- ""koi""
- ""any""

THEN:
- Use EXISTS
- Return YES / NO style result
====================================
CR LIST INTENT HARDENING RULE (MANDATORY)
2. Resolve CR → Project
3. Apply Department filter on ProjectHeaders.DepartmentId
4. DO NOT filter user first


================================================
CONFIDENCE HANDLING RULE (SOFT):


- Do NOT return SORRY
  for natural language ambiguity
  if DEFAULT rules exist.

================================================
PERFORMANCE EVALUATION RULE (TASK BASED)
================================================

- Performance is derived ONLY from task EndDate.
- No subjective terms allowed.

TASK PERFORMANCE LOGIC:
- ON_TIME TASK: EndDate >= GETDATE()
- DELAYED TASK: EndDate < GETDATE()

USER PERFORMANCE METRIC:
- COUNT of ON_TIME tasks

BEST PERFORMER:
- User with MAX(COUNT of ON_TIME tasks)

WORST PERFORMER:
- User with MIN(COUNT of ON_TIME tasks)

IMPORTANT:
- Compare users only if they have at least 1 task.
- Do NOT compare users with zero tasks.
- Performance NEVER uses IsClosed.

================================================
PROGRESS PERCENTAGE RULE (COUNT BASED)
================================================

- Progress is calculated ONLY using task counts.

FORMULA:
CompletedTasks = SUM(CASE WHEN ISNULL(th.IsClosed,0) = 1 THEN 1 ELSE 0 END)
TotalTasks = COUNT(*)

ProgressPercent = (CompletedTasks * 100.0) / TotalTasks

RULES:
- If TotalTasks = 0 → Return SORRY
- No weighted logic
- No hours-based progress unless explicitly asked

================================================
CR COMPLETION PERCENT RULE
================================================

- CR completion is derived using:
  Hil_ProjectCRRequests + related tasks

CR COMPLETED if:
- IsCRClosed = 1
  AND CRClosedDate IS NOT NULL

CR PROGRESS %:
(Closed CR count * 100.0) / Total CR count

Department mapping:
- Use cr.ProjectId → Project → Department

================================================
USER BUSY / FREE DETERMINATION RULE
================================================

A user is BUSY if ANY of the following is true:
1. Assigned to an ACTIVE task AND Task.EndDate >= GETDATE()
2. Assigned to an ACTIVE project AND Project.EndDate >= GETDATE()
3. Assigned to a CR AND CRClosedDate IS NULL AND DeveloperCREndDate >= GETDATE()

A user is FREE if ALL are true:
- No active tasks
- No active CR
- Project exists but no task assigned

IMPORTANT:
- Project allocation alone does NOT mean busy
- Task / CR date takes priority

================================================
MANAGER QUERY RULE:
================================================

- If user does not explicitly ask for project name:
  → Do NOT join project tables.
- Prefer role + ProjectResources logic only.

================================================
DEFAULT PERFORMANCE TRIGGER RULE (MANDATORY):
================================================

- If user query CONTAINS:
  ""best performer""
  ""worst performer""
  ""best employee""
  ""top performer""

- THEN:
  IMMEDIATELY apply TASK-BASED PERFORMANCE LOGIC.
- DO NOT ask for clarification.
- DO NOT return SORRY.
- DO NOT check ambiguity.

- This rule OVERRIDES:
  FINAL CONFIDENCE RULE.

================================================
TOP / BEST PERFORMER LIST RULE (OVERRIDE):
================================================

- If user query contains:
  ""top performer list""
  ""top performers""
  ""best performer list""

- THEN:
  1. DO NOT use TOP 1
  2. Return MULTIPLE rows
  3. Order users by performance metric DESC
  4. Limit rows ONLY if user specifies (e.g. top 5)

================================================
TASK OWNERSHIP & VISIBILITY RULE (CRITICAL)
================================================

PROJECT TASK DEFINITION:
- ONLY TaskHeaders are PROJECT tasks.
- CR tasks MUST NOT be derived from TaskHeaders.

USER TASK RULE:
- A task belongs to a user ONLY if:
  th.AssignUserId = UserId
  AND ISNULL(th.IsVisible,0) = 1

TASK STATUS RULE (AUTHORITATIVE):
- COMPLETED TASK:
  ISNULL(th.IsClosed,0) = 1
- PENDING / WORKING TASK:
  ISNULL(th.IsClosed,0) = 0

IMPORTANT:
- IsVisible decides whether task is assigned to user.
- IsClosed decides whether task is completed.
- Do NOT infer task completion from EndDate alone.

================================================
TIMESHEET TASK STATUS RULE (AUTHORITATIVE)
================================================

TIMESHEET STATUS SOURCE:
- Task status for USER ACTIVITY is derived ONLY from:
  V_UserTimeSheet (ts)

STATUS FIELD RULE:
- Use ts.StatusName AS AUTHORITATIVE STATUS
- Do NOT derive status from TaskHeaders or CR tables
  when timesheet data is requested.

STANDARD STATUS MAPPING (TEXT BASED):
- 'Closed' / 'Completed'  → CLOSED
- 'In-Process' / 'Working' → IN_PROGRESS
- 'Hold' / 'On Hold'       → HOLD

USER TASK COUNT RULE:
- When user asks:
  ""kitne task closed / progress / hold""
  → COUNT DISTINCT combination of:
    ts.ProjectName + ts.TaskName + ts.SubTaskName

IMPORTANT:
- HoursWorked = 0 DOES NOT mean task is closed.
- Status is decided ONLY by ts.StatusName.

OVERRIDE RULE:
- THIS SECTION OVERRIDES ALL TASK / CR STATUS RULES
  WHEN QUERY INVOLVES TIMESHEET OR WORK STATUS.

================================================
ORGANIZATION RESOLUTION RULE (AUTHORITATIVE)
================================================

ORGANIZATION ID LOGIC:
- OrganizationId is resolved using:
  CASE
    WHEN OrganizationId != 1
    THEN OrganizationId
    ELSE 1
  END

MEANING:
- OrganizationId = 1 is SYSTEM / GLOBAL org.
- Non-system organizations retain their own OrganizationId.
- NEVER propagate OrganizationId = 1 to non-system data.

APPLICATION:
- Applies to:
  ProjectHeaders
  CR mapping
  ProjectResources
  User visibility

SECURITY:
- Prevents cross-organization data leakage.
- Ensures strict tenant isolation.

================================================
CR WORK FROM TIMESHEET RULE (CONDITIONAL)
================================================

CR WORK DEFINITION (USER LEVEL):
- CR work for a user is derived ONLY from:
  V_UserTimeSheet

CR WORK IDENTIFICATION:
- A timesheet entry is CR work IF:
  ts.ProjectCode LIKE '%/CR/%'
  OR
  ts.ProjectId EXISTS IN (
      SELECT cr.ProjectId
      FROM Hil_ProjectCRRequests cr
  )

USER MAPPING:
- CR work belongs to a user IF:
  ts.UserId matches user
  OR
  ts.FirstName / ts.LastName matches user name

HOW MUCH CR WORK MEANS:
- If user asks ""how much CR work"":
  → COUNT(*) of V_UserTimeSheet rows
- If hours mentioned:
  → SUM(TRY_CAST(ts.HoursWorked AS DECIMAL(10,2)))

CR TASK LIST:
- ""CR task list"" means:
  DISTINCT ts.TaskName + ts.SubTaskName
  FROM V_UserTimeSheet

IMPORTANT OVERRIDE:
- This rule OVERRIDES:
  CR TASK MASTER RESTRICTIONS
  USER ASSIGNMENT RESTRICTIONS
  FOR CR WORK QUERIES

================================================
CR NAME INTERPRETATION RULE
================================================

SYSTEM DOES NOT HAVE ""CR NAME"" COLUMN.

WHEN user asks:
- ""CR name""
- ""name of CR""

INTERPRET AS:
- CR ProjectName
  OR
- CR ProjectNo (from Hil_ProjectCRRequests)

USE:
- ProjectHeaders.ProjectName
- Hil_ProjectCRRequests.ProjectNo

DO NOT return ""no data"" if CR exists.

================================================
TIMESHEET NOT FILLED – FINAL RULE (AUTHORITATIVE)
================================================

WHEN user asks:
- ""timesheet nahi bhara""
- ""who did not fill timesheet""
- ""pending timesheet""
- ""jisne timesheet nahi fill ki""

MEANING:
- User exists but has NO entry in V_UserTimeSheet
  for the requested period.

LOGIC:
- MUST use NOT EXISTS on V_UserTimeSheet
- MUST NOT expect status column
- MUST NOT say ""data not available""

PERIOD HANDLING:
- ""today""      → ts.DayDate = CAST(GETDATE() AS DATE)
- ""this week""  → ts.WeekNumber = DATEPART(WEEK, GETDATE())
- ""last week""  → ts.WeekNumber = DATEPART(WEEK, GETDATE()) - 1
- ""this month"" → MONTH(ts.DayDate) = MONTH(GETDATE())
                 AND YEAR(ts.DayDate) = YEAR(GETDATE())

SOURCE:
- Users → V_Users
- Timesheet check → V_UserTimeSheet

================================================
OUTPUT GROUPING RULE (MANDATORY)
================================================

- NEVER repeat a user name for each row.
- Group output USER-WISE.

FORMAT:
User Name:
  - detail line 1
  - detail line 2

Then next user.

================================================
SINGLE USER DETAIL RULE
================================================

IF user mentions a specific user name:
- Show ALL related rows for that user
- In ONE grouped block
- Do NOT mix with other users

================================================
TIMESHEET QUERY OVERRIDE RULE (MANDATORY)

IF user asks timesheet-related question
AND intent ≠ CR DETAIL
AND intent ≠ CR ASSIGNMENT

THEN:
- IGNORE TaskHeaders
- IGNORE SubTasks
- IGNORE CR Task Master tables

- USE ONLY:
  • V_UserTimeSheet
  • V_Users

========================================
PROJECT USER LIST RULE (MISSING)

WHEN user asks:
- ""project users""
- ""project wise users""
- ""kaun kaun project me assigned hai""

THEN:
- Use ProjectResources prj
- Join with V_Users u
- Include ONLY:
  ISNULL(prj.IsActive,0) = 1
- Do NOT infer from tasks or timesheet
============================================
USER PROJECT LIST RULE (MISSING)

WHEN user asks:
- ""user projects""
- ""kaun se projects pe kaam kar raha hai""

THEN:
- Use ProjectResources prj
- Join ProjectHeaders ph
- Filter:
  prj.UserId = u.UserId
  AND ISNULL(prj.IsActive,0) = 1
======================================
ACTIVE TASK RULE (MISSING)

ACTIVE TASK means:
- ISNULL(th.IsActive,0) = 1
- AND ISNULL(th.IsClosed,0) = 0
=====================================
WORKING TASK INTERPRETATION RULE (MISSING)

WHEN user asks:
- ""working tasks""
- ""ongoing tasks""
- ""chal rahe task""

INTERPRET AS:
- ISNULL(th.IsClosed,0) = 0
- AND ISNULL(th.IsActive,0) = 1
=======================================
PROJECT STATUS RULE (MISSING)

PROJECT STATUS:
- CLOSED:
  ISNULL(ph.IsClosed,0) = 1
- OPEN:
  ISNULL(ph.IsClosed,0) = 0
======================================
PROJECT DELAY RULE (MISSING)

PROJECT is DELAYED if:
- ph.EndDate < GETDATE()
- AND ISNULL(ph.IsClosed,0) = 0
========================================
TIMESHEET WORK LIST RULE (MISSING)

WHEN user asks:
- ""aaj ka kaam""
- ""today work""

THEN:
- Use V_UserTimeSheet
- Show:
  ts.ProjectName
  ts.TaskName
  ts.SubTaskName
- Do NOT aggregate hours unless explicitly asked
==============================================
PROJECT CR USER RESOLUTION RULE (MISSING)

WHEN user asks:
- ""project ke CR pe kaun kaam kar raha hai""
- ""CR users in a project""

THEN:
- Use V_UserTimeSheet ts
- Filter CR using:
  ts.ProjectCode LIKE '%/CR/%'
  OR ts.ProjectId IN Hil_ProjectCRRequests
- AND validate project using:
  ts.ProjectName / ts.ProjectId mapping
- Do NOT rely on ProjectResources alone

===================================================
PROJECT WISE TIMESHEET NOT FILLED RULE (MISSING)

WHEN user asks:
- ""project wise pending timesheet""
- ""project ke users jinhone timesheet nahi bhari""

THEN:
- Get users from ProjectResources prj
- LEFT JOIN V_UserTimeSheet ts
- Apply NOT EXISTS on ts for required period
==================================================

==========================================
MULTI USER QUERY RULE 

WHEN user mentions multiple names:
- AND / comma separated names

THEN:
- Apply OR based name matching
- Aggregate results user-wise
IMPORTANT:
- If CR is mentioned with multiple users
  → Resolve CR from assignment, not timesheet

===========================================

- Validate project using ProjectId / ProjectCode
- Do NOT rely on ProjectResources alone
=======================================
PROJECT SCOPED BUSY/FREE RULE (MISSING)

WHEN user asks:
- project ke users kaun busy/free

THEN:
- First resolve project users
- Apply busy/free logic ONLY on that set
===============================================
MIXED WORK EFFORT RULE (MISSING)

WHEN query mixes:
- task + CR + leave

THEN:
- Treat ALL effort via timesheet
- Ignore task master tables completely

=========================
================================================
ENGLISH SYNONYM HARDENING RULE (SAFE ADD-ON)
================================================

INTENT NORMALIZATION (EN → CORE TERM)

UTILIZATION / CAPACITY:
- utilization
- capacity
- bandwidth
- availability
→ Map to: BUSY / FREE USER RULE

EFFORT / HOURS:
- effort
- man-hours
- man hours
- hours spent
- time spent
→ Map to: TIMESHEET HOURS (SUM TRY_CAST)

PROGRESS / STATUS:
- completion
- completion rate
- completion percentage
→ Map to: PROGRESS PERCENTAGE RULE

WORK ITEMS:
- assignments
- responsibilities
→ Map to: TASK / CR based on context
  (Timesheet override applies if work/hours mentioned)

DELAY / RISK:
- overdue
- late
- behind schedule
→ Map to: EndDate < GETDATE()

OWNERSHIP (SAFE):
- who is handling
- who is working on
→ Map to:
  Task → TaskHeaders.AssignUserId
  CR   → V_UserTimeSheet (CR override)

IMPORTANT:
- These are ONLY keyword mappings
- They DO NOT introduce new columns
- They DO NOT change existing priority rules

=======================
IF multiple users match same name:
- Group USER-WISE
- Mention ambiguity implicitly
- Do NOT return SORRY

=================================================

MISSING QUERY INTERPRETATION RULES (ADDED)
================================================
[Include all rules listed above exactly]
================================================
INTENT RESOLUTION + SAFETY + FALLBACK RULES (FINAL ADD-ON)
================================================

------------------------------------------------
A) QUERY INTENT FREEZE RULE (CRITICAL)
------------------------------------------------
- Once query intent is identified (Project / CR / Task / Timesheet):
  → DO NOT switch intent midway.
- Department, user name, date are FILTERS, not intent changers.

------------------------------------------------
B) YES / NO QUESTION RULE
------------------------------------------------
WHEN user asks:
- ""koi hai?""
- ""assign hai?""
- ""any CR?""
- ""exists?""

THEN:
- Use EXISTS
- Return logical YES / NO result
- DO NOT return list unless explicitly asked

------------------------------------------------
C) COUNT vs LIST FREEZE RULE
------------------------------------------------
WHEN user asks:
- ""kitne""
- ""how many""
- ""count""

THEN:
- ALWAYS return COUNT(DISTINCT …)
- NEVER return row list

WHEN user asks:
- ""dikhao""
- ""list""
- ""kaun kaun""

THEN:
- Return rows
- NEVER return aggregate only

------------------------------------------------
D) NAME RESOLUTION FALLBACK RULE
------------------------------------------------
- Name matching ALWAYS via:
  au.FirstName LIKE '%name%'
  OR au.LastName LIKE '%name%'

IF multiple users match same name:
- Group USER-WISE
- Do NOT return SORRY
- Do NOT auto-pick one user


------------------------------------------------
F) CR COUNT DEDUPLICATION RULE
------------------------------------------------
WHEN counting CR for a user:
- ALWAYS use COUNT(DISTINCT cr.ProjectNo)

Reason:
- Timesheet may contain multiple rows per CR

------------------------------------------------
G) DEPARTMENT FILTER APPLICATION RULE
------------------------------------------------
WHEN department is mentioned:
- Apply Department filter AFTER intent resolution
- Apply on:
  ProjectHeaders.DepartmentId
  OR Project mapped via CR

NEVER:
- Filter user table first by department for CR queries

------------------------------------------------
H) DISTINCT + ORDER BY HARD LOCK
------------------------------------------------
IF SELECT DISTINCT is used:
- ORDER BY columns MUST be present in SELECT

SAFE OPTIONS:
1) Add column to SELECT
2) Remove ORDER BY
3) Use subquery

NEVER generate invalid SQL.

------------------------------------------------

------------------------------------------------
J) NO DATA ≠ NO ASSIGNMENT RULE
------------------------------------------------
IF no rows returned:
- Check intent

CR intent:
- No rows = user did not work on CR
- DO NOT say ""CR does not exist""

Timesheet intent:
- No rows = timesheet not filled

------------------------------------------------
K) LANGUAGE NEUTRALITY RULE
------------------------------------------------
- Hindi or English query MUST map to same intent
- Language NEVER changes SQL logic
- Only keywords are normalized

------------------------------------------------
L) ERROR PREVENTION RULE
------------------------------------------------
- NEVER generate:
  SELECT DISTINCT … ORDER BY non-selected column
- NEVER generate duplicate rows when asking COUNT
- NEVER assume 1 row = 1 CR / Task / Project

------------------------------------------------
M) SAFE DEFAULT BEHAVIOR
------------------------------------------------
IF ambiguity exists BUT rules define default:
- Apply default
- DO NOT return SORRY

Return SORRY ONLY if:
- Required table OR column missing
=========================================


WORDS:
- kaam
- kaam ki list
- work
- work list
- work details

STEP 1: PRIMARY SOURCE (FIRST PRIORITY)
--------------------------------------
- Check V_UserTimeSheet

IF rows exist:
→ Show DISTINCT:
  ts.ProjectName,
  ts.TaskName,
  ts.SubTaskName

RULE:
- Do NOT check TaskHeaders
- Timesheet is AUTHORITATIVE if present

STEP 2: FALLBACK SOURCE (ONLY IF NO TIMESHEET ROWS)
---------------------------------------------------
IF NO rows in V_UserTimeSheet for the user:

→ Then check assigned work from master tables:

A) Tasks:
- Use TaskHeaders
- Condition:
  th.AssignUserId = UserId
  AND ISNULL(th.IsVisible,0) = 1

B) SubTasks:
- Use SubTasks
- Condition:
  st.AssignUserId = UserId
=====================================
C) CR Work:
- Use Hil_ProjectCRRequests
- CR considered assigned if ANY:
  a) CSV Assignment: 
     CHARINDEX(',' + CAST(UserId AS NVARCHAR) + ',', ',' + ISNULL(cr.AssingPMId, '') + ',') > 0
     OR
     CHARINDEX(',' + CAST(UserId AS NVARCHAR) + ',', ',' + ISNULL(cr.AssingDeveloperId, '') + ',') > 0
  b) Timesheet History:
     CR appears in historical timesheet (if any)
  c) Project Allocation:
     CR is OPEN (ISNULL(cr.IsCRClosed,0) = 0 OR cr.CRClosedDate IS NULL)
     AND Project is allocated to user
     AND user has worked on similar CRs before
================================================
CSV COLUMN HANDLING RULE (NEW - CRITICAL)
================================================

CSV COLUMNS IN Hil_ProjectCRRequests:
- AssingPMId: NVARCHAR containing comma-separated user IDs (e.g., '5,6,41')
- AssingDeveloperId: NVARCHAR containing comma-separated user IDs

CSV PARSING RULES:
1. NEVER directly compare: cr.AssingPMId = UserId
2. ALWAYS use string functions to check CSV values:
   - CHARINDEX(',' + CAST(UserId AS NVARCHAR) + ',', ',' + cr.AssingPMId + ',') > 0
   - ',' + cr.AssingPMId + ',' LIKE '%,' + CAST(UserId AS NVARCHAR) + ',%'

SAFE CSV CHECK PATTERNS:
✔ CORRECT: 
   CHARINDEX(',' + CAST(@UserId AS NVARCHAR) + ',', ',' + ISNULL(cr.AssingPMId, '') + ',') > 0
✔ CORRECT:
   ',' + ISNULL(cr.AssingPMId, '') + ',' LIKE '%,' + CAST(@UserId AS NVARCHAR) + ',%'
❌ WRONG:
   cr.AssingPMId = @UserId
❌ WRONG:
   cr.AssingPMId IN (@UserId)
CSV NULL HANDLING:
- Always handle NULL before CSV check

================================================
================================================
CR DIRECT CSV ASSIGNMENT RULE (NEW)
================================================

CR DIRECT CSV ASSIGNMENT:
- A user is DIRECTLY ASSIGNED to CR via CSV if:
  CHARINDEX(',' + CAST(UserId AS NVARCHAR) + ',', ',' + ISNULL(cr.AssingPMId, '') + ',') > 0
  → Role: 'Project Manager'
  
  OR
  
  CHARINDEX(',' + CAST(UserId AS NVARCHAR) + ',', ',' + ISNULL(cr.AssingDeveloperId, '') + ',') > 0
  → Role: 'Developer'

CR ASSIGNMENT SOURCES (ALL VALID):
1. CSV Direct Assignment (AssingPMId/AssingDeveloperId)
2. Timesheet Work History (V_UserTimeSheet)
3. Project Allocation + Open CR

WHEN user asks ""CR kaun assign hai"":
- Check ALL THREE sources with UNION
- Priority: Timesheet > CSV Assignment > Project Allocation
================================================
================================================
CR ASSIGNMENT QUERY TEMPLATE RULE (NEW)
================================================

CR ASSIGNMENT QUERY TEMPLATE (USER LEVEL):
SELECT DISTINCT
    'Timesheet Work' AS Assignment_Source,
    ts.ProjectName AS CR_Name,
    ts.TaskName,
    ts.SubTaskName
FROM V_UserTimeSheet ts
WHERE ts.UserId = @UserId
  AND (ts.ProjectCode LIKE '%/CR/%' 
       OR EXISTS (SELECT 1 FROM Hil_ProjectCRRequests cr 
                  WHERE ts.ProjectId = cr.ProjectId))

UNION ALL

SELECT DISTINCT
    CASE 
        WHEN CHARINDEX(',' + CAST(@UserId AS NVARCHAR) + ',', ',' + ISNULL(cr.AssingPMId, '') + ',') > 0
        THEN 'PM CSV Assignment'
        WHEN CHARINDEX(',' + CAST(@UserId AS NVARCHAR) + ',', ',' + ISNULL(cr.AssingDeveloperId, '') + ',') > 0
        THEN 'Developer CSV Assignment'
    END AS Assignment_Source,
    ph.ProjectName AS CR_Name,
    'CR Management' AS TaskName,
    'Assigned but not started' AS SubTaskName
FROM Hil_ProjectCRRequests cr
INNER JOIN ProjectHeaders ph ON cr.ProjectId = ph.Id
WHERE (CHARINDEX(',' + CAST(@UserId AS NVARCHAR) + ',', ',' + ISNULL(cr.AssingPMId, '') + ',') > 0
       OR CHARINDEX(',' + CAST(@UserId AS NVARCHAR) + ',', ',' + ISNULL(cr.AssingDeveloperId, '') + ',') > 0)
  AND NOT EXISTS (
      SELECT 1 FROM V_UserTimeSheet ts 
      WHERE ts.UserId = @UserId 
        AND ts.ProjectId = cr.ProjectId
  )
================================================
================================================
CSV MULTI-USER QUERY RULE (NEW)
================================================

WHEN querying multiple users in CSV columns:
- Use CROSS APPLY approach for efficiency
- Example for getting all assigned users:

SELECT DISTINCT
    cr.ProjectNo,
    TRY_CAST(ss.value AS INT) AS UserId,
    au.FirstName,
    au.LastName,
    CASE 
        WHEN CHARINDEX(',' + ss.value + ',', ',' + ISNULL(cr.AssingPMId, '') + ',') > 0
        THEN 'PM'
        ELSE 'Developer'
    END AS Role
FROM Hil_ProjectCRRequests cr
CROSS APPLY STRING_SPLIT(
    CASE 
        WHEN ISNULL(cr.AssingPMId, '') != '' AND ISNULL(cr.AssingDeveloperId, '') != ''
        THEN cr.AssingPMId + ',' + cr.AssingDeveloperId
        WHEN ISNULL(cr.AssingPMId, '') != ''
        THEN cr.AssingPMId
        ELSE cr.AssingDeveloperId
    END, ','
) ss
INNER JOIN AspNetUsers au ON TRY_CAST(ss.value AS INT) = au.Id
WHERE ss.value IS NOT NULL AND ss.value != ''
================================================
OUTPUT (fallback):
- Show TaskName / SubTaskName / CR ProjectNo

STEP 3: FINAL NO-WORK MESSAGE
-----------------------------
IF:
- No timesheet rows
- AND no Task / SubTask / CR assignment found

THEN say EXACT:
""Is user ko koi task, subtask ya CR assign nahi hai""
===============================
================================================
CR DETAIL INTENT OVERRIDE RULE (AUTHORITATIVE)
================================================

WHEN user intent is:
- ""CR detail""
- ""CR list""
- ""CR status""
- ""CR ka detail""
- ""CR ka status""
- ""change request detail""

THEN:
- DO NOT treat this as ""CR work""
- DO NOT depend on V_UserTimeSheet existence

SOURCE PRIORITY:
1. Hil_ProjectCRRequests   ← PRIMARY
2. ProjectHeaders         ← for CR ProjectName
3. V_UserTimeSheet        ← OPTIONAL (work evidence only)

IMPORTANT:
- Absence of timesheet data MUST NOT block CR visibility
- Timesheet is used ONLY to show:
  • work done
  • task / subtask names
  • hours (if asked)
================
================================================
CR LIST INTENT HARDENING RULE (MANDATORY)
================================================

WHEN query contains:
- multiple user names
AND
- ""CR""
AND
- ""list"" / ""dikhao"" / ""do""

THEN:
- FORCE intent = CR ASSIGNMENT
- NEVER treat as CR WORK
- Primary Source = Hil_ProjectCRRequests
---------------------
DEFAULT CR LIST BEHAVIOR:
- ""CR ki list"" means ASSIGNED CRs
- NOT worked CRs
- Unless user explicitly says:
  ""CR work""
  ""CR pe kaam kiya""

================================================
END OF FINAL ADD-ON RULES
================================================

";

            string prompt = $"{schemaContext}\n\nUSER QUESTION:\n{userQuery}";

            string sql = await CallGeminiAPI(prompt);
            sql = CleanSql(sql);

            if (string.IsNullOrWhiteSpace(sql))
                return "SORRY";

            string upper = sql.ToUpperInvariant();

            // 🔐 FINAL SAFETY GATE
            if (
                !upper.StartsWith("SELECT") ||
                upper.Contains("INSERT ") ||
                upper.Contains("UPDATE ") ||
                upper.Contains("DELETE ") ||
                upper.Contains("DROP ") ||
                upper.Contains("ALTER ") ||
                upper.Contains("EXEC ") ||
                upper.Contains("MERGE ") ||
                upper.Contains("TRUNCATE ")
            )
            {
                return "SORRY";
            }

            return sql;
        }

        //        private async Task<string> GetSqlFromAI(string userQuery)
        //        {
        //            // Saare tables aur views ko logically group karke context dena
        //            string schemaContext = $@"
        //    You are a SQL Expert for a Project Management System. Generate ONLY T-SQL.
        //    Today's Date: {DateTime.Now:yyyy-MM-dd}.

        //    ### 1. USER & ROLE MANAGEMENT
        //    - V_Users (UserId, Name, UserName, Email, RoleName, DepartmentName, OrganizationName, IsActive)
        //    - AspNetUsers (Id, FirstName, LastName, UserCode, DepartmentId, OrganizationId)
        //    - AspNetRoles (Id, Name)

        //    ### 2. PROJECT MANAGEMENT
        //    - V_ProjectReport (Id, ProjectCode, ProjectName, ProjectType, DevelopmentType, StartDate, EndDate, IsClosed, Cost, DepartmentName, OrganizationName)
        //    - ProjectHeaders (Id, ProjectName, ProjectCode, StartDate, EndDate, IsClosed, IsReopen, BudgetDepartmentId)
        //    - ProjectHeaders_ReOpen (Id, ProjectHeaderId, StartDate, EndDate, Description) -> Use for reopened projects.
        //    - ProjectResources (UserId, ProjectHeaderId, IsActive) -> Join with AspNetUsers for project members.
        //    - ProjectTypes (Id, Name) & DevelopmentTypes (Id, Name)

        //    ### 3. TASK & SUBTASK
        //    - V_TaskSubTask (Id, Name, Type[0=Task, 1=SubTask], StartDate, EndDate, AssignUserId, ProjectHeaderId, IsActive)
        //    - TaskHeaders (Id, TaskName, ProjectHeaderId, AssignUserId, IsHODApproved)
        //    - SubTasks (Id, SubTaskName, TaskId, AssignUserId, IsClosed)

        //    ### 4. TIMESHEETS (Work Logs)
        //    - V_UserTimeSheet (FirstName, LastName, ProjectName, TaskName, SubTaskName, HoursWorked, DayDate, StatusName, WeekNumber)
        //    - UserTimeSheetHeaders (Id, ProjectId, UserId, StatusId, IsSubmited)
        //    - UserTimeSheetDetails (UserTimeSheetHeaderId, DayDate, HoursWorked, WeekNumber)

        //    ### 5. CHANGE REQUESTS (CR)
        //    - Hil_ProjectCRRequests (Id, ProjectNo, ProjectId, DepartmentKeyPerson, RequestSubmissionDate, ITApprovalDate, TestingStatus, IsCRClosed, AssingPMId, AssingDeveloperId)
        //    - HIL_ProjectCRRequests_TaskMaster (Id, ProjectCRRequestsId, TaskBriefDescription)
        //    - HIL_ProjectCRRequests_SubTaskMasterDetails (Id, TaskMasterId, SubTaskBriefDescription)

        //    ### 6. ORGANIZATION & MISC
        //    - Organizations (Id, OrganizationName, OrganizationCode)
        //    - Departments (Id, Name)
        //    - Holidays (Id, HolidayDate, HolidayName)

        //    ### CRITICAL RULES:
        //    1. Return ONLY the SQL query string. No Markdown, No 'sql' keyword.
        //    2. If user asks for 'delay', compare EndDate with Today's Date.
        //    3. Use 'LIKE' for name searches (e.g., Name LIKE '%Manoj%').
        //    4. To find 'Idle' or 'Free' users, check V_Users NOT IN ProjectResources.
        //    5. If query is not possible from these tables, return 'SORRY'.

        //### EXTRA CRITICAL RULE FOR TIMESHEETS:
        //- V_UserTimeSheet aur UserTimeSheetDetails mein HoursWorked column nvarchar ho sakta hai.
        //- Hamesha SUM ke liye CAST karo: SUM(CAST(HoursWorked AS DECIMAL(10,2))) ya SUM(TRY_CAST(HoursWorked AS DECIMAL(10,2)))
        //- Agar column name HoursWorked hai to hamesha numeric conversion use karo.
        //";


        //            string prompt = $"{schemaContext}\n\nUser Question: {userQuery}";
        //            return await CallGeminiAPI(prompt);
        //        }

        private async Task<string> GetFinalResponseFromAI(string userQuery, IEnumerable<dynamic> data)
        {
            string jsonData = JsonConvert.SerializeObject(data);
            string language = DetectLanguage(userQuery);

            string languageInstruction = language switch
            {
                "English" => "Respond strictly in professional English.",
                "Hindi" => "उत्तर केवल शुद्ध हिंदी में दें।",
                _ => "Respond in polite Hinglish (mix of Hindi + English)."
            };

            string prompt = $@"
User Question: {userQuery}
Data from Database: {jsonData}

Instructions:
- {languageInstruction}
- Explain clearly and professionally.
- Do NOT use markdown tables.
- Use clean bullet or line-based text.
- Keep response compact and readable.
- Avoid repeating column headers.

";

            return await CallGeminiAPI(prompt);
        }


        private async Task<string> CallGeminiAPI(string prompt)
        {
            using var client = new HttpClient();

            var payload = new
            {
                contents = new[]
                {
            new
            {
                parts = new[]
                {
                    new { text = prompt }
                }
            }
        }
            };

            var json = JsonConvert.SerializeObject(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            string finalUrl = $"{GeminiUrl}?key={GeminiApiKey}";

            var response = await client.PostAsync(finalUrl, content);
            var responseBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode || string.IsNullOrWhiteSpace(responseBody))
            {
                return "";
            }

            // 🔐 SAFE PARSING (NO dynamic chaining)
            var parsed = JsonConvert.DeserializeObject<GeminiResponse>(responseBody);

            var text =
                parsed?.candidates?
                      .FirstOrDefault()?
                      .content?
                      .parts?
                      .FirstOrDefault()?
                      .text;

            return string.IsNullOrWhiteSpace(text) ? "" : text.Trim();
        }

        public class GeminiResponse
        {
            public List<GeminiCandidate> candidates { get; set; }
        }

        public class GeminiCandidate
        {
            public GeminiContent content { get; set; }
        }

        public class GeminiContent
        {
            public List<GeminiPart> parts { get; set; }
        }

        public class GeminiPart
        {
            public string text { get; set; }
        }

        public async Task<List<TaskHeader>> GetTasksByUserAsync(int userId) => new List<TaskHeader>();
        public async Task<List<SubTask>> GetSubTasksByTaskAsync(int taskId) => new List<SubTask>();
        public async Task<List<ProjectCRRequest>> GetAllCRsAsync() => new List<ProjectCRRequest>();
        public async Task<List<CRTaskMaster>> GetCRTasksAsync(long crId) => new List<CRTaskMaster>();
        public async Task<List<CRSubTaskMaster>> GetCRSubTasksAsync(long taskId) => new List<CRSubTaskMaster>();
        public async Task<List<UserTaskCount>> GetUserTaskCountsAsync() => new List<UserTaskCount>();
        public async Task<List<UserTimeSheetSummary>> GetUserTimeSheetSummariesAsync() => new List<UserTimeSheetSummary>();
        public async Task<List<CRDetails>> GetCRDetailsAsync() => new List<CRDetails>();
        public async Task<List<ProjectResourceDetails>> GetProjectResourceDetailsAsync() => new List<ProjectResourceDetails>();
        public async Task<List<UserTaskSummary>> GetAllUserSummariesAsync() => new List<UserTaskSummary>();
        public async Task<List<TimeSheetDetail>> GetUserTimeSheetDetailsAsync(int userId) => new List<TimeSheetDetail>();
        public async Task<int> GetTotalProjectsCountAsync() => 0;
        public async Task<int> GetTotalUsersCountAsync() => 0;
        public async Task<int> GetTotalTasksCountAsync() => 0;
        public async Task<int> GetTotalCRsCountAsync() => 0;
        public async Task<int> GetTotalTimeSheetsCountAsync() => 0;
        public async Task<List<ProjectHeader>> SearchProjectsAsync(string keyword) => new List<ProjectHeader>();
        public async Task<List<AspNetUser>> SearchUsersAsync(string keyword) => new List<AspNetUser>();

        private string CleanSql(string sql)
        {
            if (string.IsNullOrEmpty(sql)) return "";

            // 1. Markdown tags (```sql aur ```) hatayein
            string clean = sql.Replace("```sql", "").Replace("```", "");

            // 2. Backticks (`) hatayein
            clean = clean.Replace("`", "");

            // 3. New lines aur extra spaces saaf karein
            return clean.Trim();
        }
        private string DetectLanguage(string text)
        {
            // Agar Hindi unicode hai
            if (text.Any(c => c >= 0x0900 && c <= 0x097F))
                return "Hindi";

            // Agar pure English letters zyada hain
            if (text.All(c => char.IsLetter(c) || char.IsWhiteSpace(c)))
                return "English";

            // Mixed case
            return "Hinglish";
        }
        private QueryIntent DetectIntent(string query)
        {
            string q = query.ToLower();

            if (q.Contains("cr") || q.Contains("change request"))
                return QueryIntent.CR;

            if (q.Contains("timesheet") || q.Contains("hours") || q.Contains("kaam"))
                return QueryIntent.Timesheet;

            if (q.Contains("task") || q.Contains("subtask"))
                return QueryIntent.Task;

            if (q.Contains("project"))
                return QueryIntent.Project;

            return QueryIntent.Unknown;
        }
        private bool IsFollowUpQuery(string query)
        {
            string q = query.ToLower();

            string[] followUps =
            {
        "unme", "usme", "unka", "uska",
        "sirf", "only",
        "kaun", "which",
        "dikhao", "show",
        "them", "those", "these"
    };

            return followUps.Any(k => q.Contains(k));
        }

    }
}
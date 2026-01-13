namespace PMSAI.WEB.Models
{
    public class IntentResult
    {
        public string Domain { get; set; }
        // Timesheet | CR | Task | Project | User

        public string Nature { get; set; }
        // Effort | Count | List | Detail | YesNo | Status

        public string Period { get; set; }
        // Today | ThisWeek | ThisMonth | Custom

        public string TargetUser { get; set; }
        // Atul | Rajesh | null

        public bool IsFollowUp { get; set; }
    }

}

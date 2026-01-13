namespace PMSAI.WEB.Models
{
    public class ConversationContext
    {
        public string LastUserQuestion { get; set; }
        public QueryIntent LastIntent { get; set; }
    }

}

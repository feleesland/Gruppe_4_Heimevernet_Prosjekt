namespace Heimevernet_Prosjekt.Models.Entities
{
    /// <summary>
    /// "Info til innbyggere": short public updates on a need, shown on the front page and the map for everyone (help with AI)
    /// Like ResourceNeedLog, but public. The name is saved as text, so it stays if the user is deleted
    /// </summary>
    public class NeedUpdate
    {
        public int Id { get; init; }
        public int ResourceNeedId { get; init; }
        public string Text { get; init; } = string.Empty;
        public string UserId { get; init; } = string.Empty;
        public string UserName { get; init; } = string.Empty;
        public DateTime At { get; init; } = DateTime.UtcNow;
    }
}
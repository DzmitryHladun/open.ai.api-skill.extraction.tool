using Skill.Extraction.Tool.Api.Entities.Users;

namespace Skill.Extraction.Tool.Api.Data.Records;

public sealed class UserSkillRecord
{
    public Guid UserId { get; set; }
    public Guid SkillId { get; set; }
    public SkillRecord Skill { get; set; } = null!;
    public SkillSource Source { get; set; }
    public decimal? Confidence { get; set; }
}

using System;
using System.Collections.Generic;

namespace hh_analysis.Models.Scaffold;

public partial class Skill
{
    public Guid SkillRecordId { get; set; }

    public Guid? JobOfferId { get; set; }

    public string? KeySkills { get; set; }

    public virtual JobOffer? JobOffer { get; set; }
}

using System;
using System.Collections.Generic;

namespace hh_analysis.Models.Scaffold;

public partial class JobOffer
{
    public Guid JobOfferId { get; set; }

    public string? HhId { get; set; }

    public string Title { get; set; } = null!;

    public string? Url { get; set; }

    public Guid? DescriptionId { get; set; }

    public DateTime? PublishedAt { get; set; }

    public DateTime? ParsedAt { get; set; }

    public int? ClusterGroup { get; set; }

    public virtual ICollection<ApiDatum> ApiData { get; set; } = new List<ApiDatum>();

    public virtual Description? Description { get; set; }

    public virtual ICollection<Skill> Skills { get; set; } = new List<Skill>();
}

using System;
using System.Collections.Generic;

namespace hh_analysis.Models.Scaffold;

public partial class Description
{
    public Guid DescriptionId { get; set; }

    public string? Content { get; set; }

    public string? CleanContent { get; set; }

    public virtual ICollection<JobOffer> JobOffers { get; set; } = new List<JobOffer>();
}

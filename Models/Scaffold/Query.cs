using System;
using System.Collections.Generic;

namespace hh_analysis.Models.Scaffold;

public partial class Query
{
    public Guid QueryId { get; set; }

    public Guid? UserId { get; set; }

    public string QueryText { get; set; } = null!;

    public DateTime? CreatedAt { get; set; }

    public virtual User? User { get; set; }
}

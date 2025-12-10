using System;
using System.Collections.Generic;

namespace hh_analysis.Models.Scaffold;

public partial class User
{
    public Guid UserId { get; set; }

    public string Email { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public DateTime? CreatedAt { get; set; }

    public virtual ICollection<Query> Queries { get; set; } = new List<Query>();
}

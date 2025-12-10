using System;
using System.Collections.Generic;

namespace hh_analysis.Models.Scaffold;

public partial class ApiDatum
{
    public Guid DataId { get; set; }

    public Guid? JobOfferId { get; set; }

    public string? EmployerName { get; set; }

    public string? EmployerId { get; set; }

    public string? AreaName { get; set; }

    public int? SalaryFrom { get; set; }

    public int? SalaryTo { get; set; }

    public string? SalaryCurrency { get; set; }

    public string? Experience { get; set; }

    public string? Employment { get; set; }

    public string? Schedule { get; set; }

    public virtual JobOffer? JobOffer { get; set; }
}

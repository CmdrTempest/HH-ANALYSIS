using hh_analysis.Dtos;
using hh_analysis.Models.Scaffold;

namespace hh_analysis.Mappers;

public static class JobOfferMapper
{
    public static JobOfferDto ToDto(this JobOffer job)
    {
        var api = job.ApiData.FirstOrDefault();
        var skills = job.Skills.FirstOrDefault()?.KeySkills;

        return new JobOfferDto(
            JobOfferId: job.JobOfferId,
            HhId: job.HhId,
            Title: job.Title,
            Url: job.Url,
            PublishedAt: job.PublishedAt,
            ParsedAt: job.ParsedAt,
            Description: job.Description?.Content,
            SalaryFrom: api?.SalaryFrom,
            SalaryTo: api?.SalaryTo,
            SalaryCurrency: api?.SalaryCurrency,
            EmployerName: api?.EmployerName,
            EmployerId: api?.EmployerId,
            AreaName: api?.AreaName,
            Experience: api?.Experience,
            Employment: api?.Employment,
            Schedule: api?.Schedule,
            Skills: skills);
    }
}


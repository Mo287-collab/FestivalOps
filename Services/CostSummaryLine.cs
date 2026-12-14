using FestivalOps.Models;

namespace FestivalOps.Services
{
   
    /// One row of the cost-estimate report (extension feature): how many people
    /// have a given role and what they are estimated to cost in total.
    
    public sealed record CostSummaryLine(PersonRole Role, int Count, decimal TotalCost);
}

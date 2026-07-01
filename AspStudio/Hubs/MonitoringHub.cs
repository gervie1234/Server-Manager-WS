using AspStudio.Models;
using AspStudio.Services.Monitoring;
using Microsoft.AspNetCore.SignalR;

namespace AspStudio.Hubs;

public class MonitoringHub : Hub
{
    private readonly IHeaderSearchService _headerSearchService;

    public MonitoringHub(IHeaderSearchService headerSearchService)
    {
        _headerSearchService = headerSearchService;
    }

    public Task<IReadOnlyList<HeaderSearchResultViewModel>> SearchHeader(string term)
    {
        return _headerSearchService.SearchAsync(term, Context.ConnectionAborted);
    }
}

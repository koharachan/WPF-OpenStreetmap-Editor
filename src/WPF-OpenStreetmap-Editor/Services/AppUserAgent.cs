using System.Net.Http;

namespace WPF_OpenStreetmap_Editor.Services;

/// <summary>
/// Identifying User-Agent for requests to OSM-operated services. The OSM API, Overpass and
/// Nominatim usage policies require a stable, versioned agent so operators can contact or
/// throttle a specific client instead of blocking generic .NET traffic.
/// </summary>
public static class AppUserAgent {
    public const string ProjectUrl = "https://github.com/CAFEMDDSTEM/WPF-OpenStreetmap-Editor";

    public static string Value { get; } =
        $"WPF-OpenStreetmap-Editor/{HelpContentService.GetVersionText(typeof(AppUserAgent).Assembly)} (+{ProjectUrl})";

    public static void ApplyTo(HttpRequestMessage request) {
        ArgumentNullException.ThrowIfNull(request);
        request.Headers.UserAgent.Clear();
        request.Headers.TryAddWithoutValidation("User-Agent", Value);
    }
}

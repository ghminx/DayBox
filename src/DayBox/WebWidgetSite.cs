using System;

namespace DayBox;

internal sealed record WebWidgetSite(HomeWidgetKind Kind, string Title, Uri Home, string WindowButton, string Symbol, string Description)
{
    private static readonly WebWidgetSite[] Sites =
    [
        new(HomeWidgetKind.NaverMap, "네이버 지도", new("https://map.naver.com/p/"), "지도 창 열기",
            "M12 22c2-3 7-7 7-13a7 7 0 1 0-14 0c0 6 5 10 7 13z M15 9a3 3 0 1 1-6 0 3 3 0 1 1 6 0", "장소를 검색하고 길찾기를 엽니다.")
    ];

    public static WebWidgetSite? Find(HomeWidgetKind kind) => Array.Find(Sites, site => site.Kind == kind);
    public static bool Supports(HomeWidgetKind kind) => Find(kind) is not null;
    public static WebWidgetSite For(HomeWidgetKind kind) => Find(kind) ?? throw new ArgumentOutOfRangeException(nameof(kind));

    public bool AllowsNavigation(string? text, out Uri? address)
    {
        if (!Uri.TryCreate(text, UriKind.Absolute, out address) || address.Scheme != Uri.UriSchemeHttps ||
            !address.IsDefaultPort || address.UserInfo.Length != 0) return false;
        return address.Host is "map.naver.com" or "m.map.naver.com";
    }

    public bool AllowsLocation(string? text) =>
        AllowsNavigation(text, out _);

    public Uri ResumeAddress(Uri? address) =>
        address is { IsAbsoluteUri: true } &&
        AllowsNavigation(address.AbsoluteUri, out _) ? address : Home;

    public Uri BrowserAddress(Uri? address)
    {
        var page = ResumeAddress(address);
        return page.AbsolutePath.StartsWith("/p/search/", StringComparison.Ordinal) ||
               page.AbsolutePath.StartsWith("/p/entry/", StringComparison.Ordinal) ||
               page.AbsolutePath.StartsWith("/p/directions/", StringComparison.Ordinal) ? page : Home;
    }
}

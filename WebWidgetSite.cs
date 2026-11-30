using System;

namespace DayBox;

internal sealed record WebWidgetSite(HomeWidgetKind Kind, string Title, Uri Home, string WindowButton, string Symbol, string Description)
{
    private static readonly WebWidgetSite[] Sites =
    [
        new(HomeWidgetKind.NaverMap, "네이버 지도", new("https://map.naver.com/p/"), "지도 창 열기",
            "M12 22c2-3 7-7 7-13a7 7 0 1 0-14 0c0 6 5 10 7 13z M15 9a3 3 0 1 1-6 0 3 3 0 1 1 6 0", "장소를 검색하고 길찾기를 엽니다."),
        new(HomeWidgetKind.SmartThings, "SmartThings", new("https://my.smartthings.com/"), "SmartThings 창 열기",
            "M3 10l9-7 9 7v11H3z M9 21v-7h6v7", "연결된 기기의 상태를 확인하고 제어합니다.")
    ];

    public static WebWidgetSite? Find(HomeWidgetKind kind) => Array.Find(Sites, site => site.Kind == kind);
    public static bool Supports(HomeWidgetKind kind) => Find(kind) is not null;
    public static WebWidgetSite For(HomeWidgetKind kind) => Find(kind) ?? throw new ArgumentOutOfRangeException(nameof(kind));

    public bool AllowsNavigation(string? text, out Uri? address)
    {
        if (!Uri.TryCreate(text, UriKind.Absolute, out address) || address.Scheme != Uri.UriSchemeHttps ||
            !address.IsDefaultPort || address.UserInfo.Length != 0) return false;
        return Kind switch
        {
            HomeWidgetKind.NaverMap => address.Host is "map.naver.com" or "m.map.naver.com",
            HomeWidgetKind.SmartThings => address.Host is "my.smartthings.com" or "account.smartthings.com" or "account.samsung.com" or "v3.account.samsung.com",
            _ => false
        };
    }

    public bool AllowsLocation(string? text) =>
        Kind == HomeWidgetKind.NaverMap && AllowsNavigation(text, out _);

    public bool KeepsSession => Kind == HomeWidgetKind.SmartThings;

    public bool AllowsSignInPopup(string? text, bool userInitiated)
    {
        if (!KeepsSession) return false;
        if (text == "about:blank") return userInitiated;
        return AllowsNavigation(text, out var address) && address!.Host != Home.Host;
    }

    public Uri ResumeAddress(Uri? address) =>
        !KeepsSession && address is { IsAbsoluteUri: true } &&
        AllowsNavigation(address.AbsoluteUri, out _) ? address : Home;

    public Uri BrowserAddress(Uri? address)
    {
        var page = ResumeAddress(address);
        if (Kind == HomeWidgetKind.SmartThings)
        {
            // 계정 전환 과정의 인증 코드와 상태값을 다른 브라우저 프로필로 전달하지 않음
            return Home;
        }
        return page.AbsolutePath.StartsWith("/p/search/", StringComparison.Ordinal) ||
               page.AbsolutePath.StartsWith("/p/entry/", StringComparison.Ordinal) ||
               page.AbsolutePath.StartsWith("/p/directions/", StringComparison.Ordinal) ? page : Home;
    }
}

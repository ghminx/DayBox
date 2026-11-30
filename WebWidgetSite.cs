using System;

namespace DayBox;

internal sealed record WebWidgetSite(HomeWidgetKind Kind, string Title, Uri Home, string WindowButton)
{
    private static readonly WebWidgetSite NaverMap = new(HomeWidgetKind.NaverMap, "네이버 지도", new("https://map.naver.com/p/"), "지도 창 열기");
    private static readonly WebWidgetSite SmartThings = new(HomeWidgetKind.SmartThings, "SmartThings", new("https://my.smartthings.com/"), "SmartThings 창 열기");

    public static bool Supports(HomeWidgetKind kind) => kind is HomeWidgetKind.NaverMap or HomeWidgetKind.SmartThings;

    public static WebWidgetSite For(HomeWidgetKind kind) => kind switch
    {
        HomeWidgetKind.NaverMap => NaverMap,
        HomeWidgetKind.SmartThings => SmartThings,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public bool AllowsNavigation(string? text, out Uri? address)
    {
        if (!Uri.TryCreate(text, UriKind.Absolute, out address) || address.Scheme != Uri.UriSchemeHttps ||
            !address.IsDefaultPort || address.UserInfo.Length != 0) return false;
        return Kind == HomeWidgetKind.NaverMap
            ? address.Host is "map.naver.com" or "m.map.naver.com"
            : address.Host is "my.smartthings.com" or "account.smartthings.com" or "account.samsung.com" or "v3.account.samsung.com";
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
        Kind == HomeWidgetKind.NaverMap && address is { IsAbsoluteUri: true } &&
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

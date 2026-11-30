using DayBox;

var folder = Directory.CreateTempSubdirectory("daybox-notes-").FullName;
try
{
    TwoNotesSurviveRestart(folder);
    DuplicateNoteIdsLeaveTheSavedTabIntact(folder);
    BackupRespectsTheSelectedRestoreScope(folder);
    PcResourceTests.ShowOnlyDiscreteGraphics();
    PcResourceTests.RestoreMetricChoices(folder);
    AgentWidgetTests.ReadCodexQuotaAndSession();
    AgentWidgetTests.ObserveClaudeAndRestoreSizes(folder);
    AgentWidgetTests.KeepEachClaudeLimitUntilReset(folder);
    ProjectLauncherTests.RestoreOrderedTargets(folder);
    ProjectLauncherTests.ContinueAfterMissingTarget();
    ProjectLauncherTests.RecoverWhenStoredTargetsAreInvalid(folder);
    BackupFormatTests.UpgradeV2AndReadItsBackup(folder);
    BackupFormatTests.UpgradeV1WithoutLosingSchedules(folder);
    WebWidgetBackupKeepsProfilesLocal(folder);
    WebWidgetNavigationKeepsSiteBoundaries();
}
finally
{
    Directory.Delete(folder, recursive: true);
}

static void TwoNotesSurviveRestart(string folder)
{
    var path = Path.Combine(folder, "restart.db");
    var firstId = Guid.NewGuid();
    var secondId = Guid.NewGuid();
    var tabId = Guid.NewGuid();
    using (var store = new CalendarStore(path))
        store.SaveUserTabsAndPanelState([
            new UserTab(tabId, "업무", [
                new(HomeWidgetKind.Note, true, firstId, "회의 준비\n안건 확인"),
                new(HomeWidgetKind.Note, false, secondId, "보낼 첨부 파일")])
        ], new(PanelTab.Home, CustomTabId: tabId));

    using var reopened = new CalendarStore(path);
    var (state, tabs) = reopened.ReadPanelConfiguration();
    var notes = tabs.Single().Widgets;
    Check(state.CustomTabId == tabId && notes.Length == 2 &&
          notes[0] == new HomeWidget(HomeWidgetKind.Note, true, firstId, "회의 준비\n안건 확인") &&
          notes[1] == new HomeWidget(HomeWidgetKind.Note, false, secondId, "보낼 첨부 파일"),
          "한 탭에 저장한 두 메모의 텍스트·순서·폭이 재실행 후 유지됨");
}

static void DuplicateNoteIdsLeaveTheSavedTabIntact(string folder)
{
    var tabId = Guid.NewGuid();
    var note = new HomeWidget(HomeWidgetKind.Note, false, Guid.NewGuid(), "원본");
    var tab = new UserTab(tabId, "업무", [note]);
    using var store = new CalendarStore(Path.Combine(folder, "invalid-note.db"));
    store.SaveUserTabsAndPanelState([tab], new(PanelTab.Home, CustomTabId: tabId));

    var rejected = false;
    try
    {
        store.SaveUserTabs([tab with { Widgets = [note, note with { NoteText = "잘못된 복제본" }] }]);
    }
    catch (InvalidDataException)
    {
        rejected = true;
    }
    Check(rejected && store.ReadPanelConfiguration().Tabs.Single().Widgets.Single() == note,
        "같은 메모 ID의 저장을 거부하고 이전 데이터 유지");
}

static void BackupRespectsTheSelectedRestoreScope(string folder)
{
    using var source = new CalendarStore(Path.Combine(folder, "source.db"));
    using var target = new CalendarStore(Path.Combine(folder, "target.db"));
    var sourceTab = new UserTab(Guid.NewGuid(), "업무", [
        new(HomeWidgetKind.Note, false, Guid.NewGuid(), "백업 시점 메모\n둘째 줄"),
        new(HomeWidgetKind.Note, true, Guid.NewGuid(), "함께 복원할 메모")]);
    var targetTab = new UserTab(Guid.NewGuid(), "집", [
        new(HomeWidgetKind.Note, true, Guid.NewGuid(), "대상 PC 메모")]);
    source.SaveUserTabsAndPanelState([sourceTab], new(PanelTab.Home, CustomTabId: sourceTab.Id));
    target.SaveUserTabsAndPanelState([targetTab], new(PanelTab.Home, CustomTabId: targetTab.Id));
    var start = DateTime.Today;
    source.SaveSchedule(new(0, "옮긴 일정", true, start, start.AddDays(1)));

    var backupFile = Path.Combine(folder, "notes.daybox");
    source.ExportBackup(backupFile);
    using var backup = target.OpenBackup(backupFile);
    target.RestoreBackup(backup, full: false);
    var afterImport = target.ReadPanelConfiguration();
    Check(afterImport.State.CustomTabId == targetTab.Id &&
          afterImport.Tabs.Single().Widgets.SequenceEqual(targetTab.Widgets) &&
          target.ReadSchedules(start, start.AddDays(1)).Single().Text == "옮긴 일정",
        "일정·덱만 가져올 때 대상 PC의 메모와 선택 탭을 유지함");

    target.RestoreBackup(backup, full: true);
    var afterRestore = target.ReadPanelConfiguration();
    Check(afterRestore.State.CustomTabId == sourceTab.Id && afterRestore.Tabs.Single().Widgets.SequenceEqual(sourceTab.Widgets),
        "전체 복원에서 선택 탭과 메모의 내용·순서·폭이 복원됨");
}

static void WebWidgetBackupKeepsProfilesLocal(string folder)
{
    var sourceDirectory = Directory.CreateDirectory(Path.Combine(folder, "map-source")).FullName;
    var destination = Directory.CreateDirectory(Path.Combine(folder, "map-target")).FullName;
    using var source = new CalendarStore(Path.Combine(sourceDirectory, "daybox.db"));
    var mapTab = new UserTab(Guid.NewGuid(), "이동", [
        new(HomeWidgetKind.NaverMap, FullWidth: true), new(HomeWidgetKind.SmartThings, FullWidth: true)]);
    source.SaveUserTabsAndPanelState([mapTab], new(PanelTab.Home, CustomTabId: mapTab.Id));
    var profiles = mapTab.Widgets.Select(widget => source.WebProfileDirectory(widget.Kind)).ToArray();
    foreach (var profile in profiles)
    {
        Directory.CreateDirectory(profile);
        File.WriteAllText(Path.Combine(profile, "test-profile"), "browser data");
    }
    var path = Path.Combine(folder, "map.daybox");
    source.ExportBackup(path);
    using var target = new CalendarStore(Path.Combine(destination, "daybox.db"));
    using var backup = target.OpenBackup(path);
    target.RestoreBackup(backup, full: true);
    var (state, tabs) = target.ReadPanelConfiguration();
    Check(profiles.Distinct().Count() == 2 && state.CustomTabId == mapTab.Id &&
          tabs.Single().Widgets.SequenceEqual(mapTab.Widgets) &&
          mapTab.Widgets.All(widget => !Directory.Exists(target.WebProfileDirectory(widget.Kind))),
          "두 웹 위젯의 탭 설정은 복원하고 각 사이트의 웹 프로필을 별도 로컬 폴더에 유지함");
}

static void WebWidgetNavigationKeepsSiteBoundaries()
{
    var smart = WebWidgetSite.For(HomeWidgetKind.SmartThings);
    var map = WebWidgetSite.For(HomeWidgetKind.NaverMap);
    var signIn = new Uri("https://account.smartthings.com/login?state=example");
    var place = new Uri("https://map.naver.com/p/entry/place/1");
    Check(smart.AllowsNavigation(signIn.AbsoluteUri, out _) &&
          smart.AllowsNavigation("https://v3.account.samsung.com/", out _) &&
          !smart.AllowsNavigation("https://account.samsung.com.example.org/", out _) &&
          !smart.AllowsNavigation("file:///C:/private.html", out _) &&
          !smart.AllowsNavigation("https://my.smartthings.com:8080/", out _) &&
          !smart.AllowsLocation(smart.Home.AbsoluteUri) && smart.BrowserAddress(signIn) == smart.Home &&
          smart.KeepsSession && !map.KeepsSession &&
          smart.AllowsSignInPopup(signIn.AbsoluteUri, userInitiated: false) &&
          smart.AllowsSignInPopup("about:blank", userInitiated: true) &&
          !smart.AllowsSignInPopup("about:blank", userInitiated: false) &&
          !smart.AllowsSignInPopup("https://account.samsung.com.example.org/", userInitiated: true) &&
          !map.AllowsSignInPopup(signIn.AbsoluteUri, userInitiated: true) &&
          map.BrowserAddress(place) == place && map.AllowsLocation(place.AbsoluteUri) &&
          !map.AllowsNavigation(signIn.AbsoluteUri, out _),
          "각 사이트의 공식 HTTPS 주소만 열고 삼성 로그인 URL을 외부 브라우저에 넘기지 않음");
}

static void Check(bool passed, string name)
{
    if (!passed) throw new InvalidOperationException(name);
    Console.WriteLine($"PASS {name}");
}

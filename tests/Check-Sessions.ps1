# Checks the packed program with a stand-in for Claude Code: the quota that it passes on to Spoke-Struo, --continue, a conversation
# that changes, a folder that is gone, and the question before it closes. For the build computers of GitHub, not for your own PC: it uses the real list of sessions.
param([Parameter(Mandatory)][string]$Zip, [Parameter(Mandatory)][string]$Pictures)
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) { throw 'This test changes your list of sessions. It runs only on GitHub.' }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type -Namespace Test -Name User32 -MemberDefinition '[DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr dialog, int id);
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);'

$dir = Join-Path ([IO.Path]::GetTempPath()) "compitum-$([guid]::NewGuid().ToString('N'))"
Expand-Archive $Zip "$dir\app"
$Pictures = (New-Item -ItemType Directory -Force $Pictures).FullName
$exe = @(Get-ChildItem "$dir\app" -Recurse -Filter Compitum.exe)[0].FullName
$one = (New-Item -ItemType Directory "$dir\one").FullName
$two = (New-Item -ItemType Directory "$dir\two").FullName
$struo = "$dir\struo"
$env:STRUO_HOME = $struo

# --- 1. the quota ---
function Send-Status([string]$json, [string]$as = '--statusline') {
    $s = [Diagnostics.ProcessStartInfo]::new($exe, $as)
    $s.UseShellExecute = $false; $s.RedirectStandardInput = $true
    $p = [Diagnostics.Process]::Start($s)
    $p.StandardInput.Write($json); $p.StandardInput.Close()
    if (-not $p.WaitForExit(20000)) { $p.Kill(); throw 'The status line does not end' }
    if ($p.ExitCode -ne 0) { throw "The status line ended with $($p.ExitCode)" }
}
$file = "$struo\quota\claude-code-cli.json"
$reset = [DateTimeOffset]::UtcNow.AddHours(2).ToUnixTimeSeconds()
$full = '{"session_id":"test","rate_limits":{"five_hour":{"used_percentage":45.5,"resets_at":' + $reset + '},"seven_day":{"used_percentage":null,"resets_at":' + $reset + '}}}'
Send-Status $full
if (Test-Path $struo) { throw 'It made a folder for Spoke-Struo on a PC without it' }
$null = New-Item -ItemType Directory "$struo\quota"
'{"schema":1,"label":"Claude Code CLI (Max)","plan":"Max","planCheckedAt":"2026-12-26T10:00:00+01:00"}' | Set-Content $file
Send-Status $full
$raw = Get-Content $file -Raw
$q = $raw | ConvertFrom-Json -DateKind String
if ($q.schema -ne 1 -or $q.fiveHour.usedPercent -ne 45.5 -or $null -ne $q.sevenDay -or $q.plan -ne 'Max' -or $q.planCheckedAt -ne '2026-12-26T10:00:00+01:00' -or
    [DateTimeOffset]::Parse($q.fiveHour.resetsAt).ToUnixTimeSeconds() -ne $reset) { throw "The quota file is wrong: $raw" }
Send-Status '{"session_id":"test"}'
if ((Get-Content $file -Raw) -ne $raw) { throw 'A status without a quota changed the quota file' }
if (@(Get-ChildItem "$struo\quota").Count -ne 1) { throw 'A temporary file was left behind' }
'The quota reaches Spoke-Struo, and an unknown figure stays unknown.'

$key = [guid]::NewGuid().ToString()
Send-Status '{"session_id":"test","transcript_path":"private","context_window":null,"rate_limits":{"five_hour":{"used_percentage":1,"resets_at":1.5}}}' "--statusline $key"
$kept = Get-Content "$env:LOCALAPPDATA\Compitum\status\$key.json" -Raw
if ($kept -match 'private' -or $kept -notmatch '"UsedPercent":1') { throw "The status file is wrong: $kept" }
'Only the figures are kept.'

# --- a stand-in for Claude Code: it notes how it was started, and then writes all the time ---
$source = @'
using System; using System.IO; using System.Threading;
static class Fake { static void Main(string[] a) {
    File.AppendAllText(Path.Combine(Environment.GetEnvironmentVariable("FAKE_CLAUDE"), "starts.txt"), Environment.CurrentDirectory + "|" + string.Join(" ", a) + "\n");
    int log = Array.IndexOf(a, "--log-file");   // as Antigravity: its log names the conversation
    if (log >= 0) File.WriteAllText(a[log + 1], "Forwarding user message to conversation 11111111-2222-3333-4444-555555555555 (items=1)\n");
    while (true) { Console.Write("."); Thread.Sleep(300); } } }
'@
Set-Content "$dir\fake.cs" $source
$null = New-Item -ItemType Directory "$dir\bin"
& powershell.exe -NoProfile -Command "Add-Type -Path '$dir\fake.cs' -OutputAssembly '$dir\bin\claude.exe' -OutputType ConsoleApplication"
if (-not (Test-Path "$dir\bin\claude.exe")) { throw 'The stand-in was not made' }
Copy-Item "$dir\bin\claude.exe" "$dir\bin\agy.exe"
$env:FAKE_CLAUDE = $dir
$env:PATH = "$dir\bin;$env:PATH"

function Start-Compitum([string]$folder, [string[]]$with) {
    $p = Start-Process $exe -ArgumentList $with -WorkingDirectory $folder -PassThru
    $null = $p.Handle
    $p
}
function Wait-Window($p) {
    for ($i = 0; $i -lt 90 -and $p.MainWindowHandle -eq 0; $i++) {
        if ($p.HasExited) { throw "Compitum ended with $($p.ExitCode)" }
        Start-Sleep -Milliseconds 500; $p.Refresh()
    }
    if ($p.MainWindowHandle -eq 0) { throw 'Compitum showed no window' }
}
function Wait-Start([string]$folder, [string]$id) {
    for ($i = 0; $i -lt 40; $i++) {
        $lines = @(Get-Content "$dir\starts.txt" -ErrorAction SilentlyContinue)
        if (@($lines | Where-Object { $_.StartsWith("$folder|--resume $id ") }).Count -eq 1) { return }
        Start-Sleep -Milliseconds 500
    }
    throw "Session $id was not continued once in ${folder}: $($lines -join ' / ')"
}
$auto = [System.Windows.Automation.AutomationElement]
function Answer-Question($p, [string]$button) {
    $null = $p.CloseMainWindow()
    $and = [System.Windows.Automation.AndCondition]::new([System.Windows.Automation.PropertyCondition]::new($auto::NameProperty, 'Close Compitum'),
        [System.Windows.Automation.PropertyCondition]::new($auto::ProcessIdProperty, $p.Id))
    for ($i = 0; $i -lt 30 -and -not $question; $i++) {
        Start-Sleep -Milliseconds 500
        $question = $auto::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $and)
    }
    if (-not $question) { throw 'Compitum did not ask before it closed' }
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = [System.Drawing.Bitmap]::new($b.Width, $b.Height)
    [System.Drawing.Graphics]::FromImage($picture).CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $picture.Save("$Pictures\close-$button.png")
    # Windows' own message box: its buttons have the numbers 1 (OK) and 2 (Cancel). 0xF5 is a click.
    $null = [Test.User32]::PostMessage([Test.User32]::GetDlgItem([IntPtr]$question.Current.NativeWindowHandle, @{ cancel = 2; ok = 1 }[$button]), 0xF5, [IntPtr]::Zero, [IntPtr]::Zero)
}

# --- 2. --continue: at the start, from a second start, and for a session that is already open ---
$a = [guid]::NewGuid().ToString(); $b = [guid]::NewGuid().ToString()
$p = Start-Compitum $one '--continue', $a
try {
    Wait-Window $p
    Wait-Start $one $a
    foreach ($id in $b, $b) {
        $second = Start-Compitum $two '--continue', $id
        if (-not $second.WaitForExit(20000) -or $second.ExitCode -ne 0) { throw 'The second start did not hand over' }
        Wait-Start $two $id
    }
    Start-Sleep -Seconds 2
    Wait-Start $two $b   # still only once
    'Sessions are continued by their id, in their own folder, and only once.'

    # /clear gives a new conversation. Compitum follows it from the first message on.
    $c = [guid]::NewGuid().ToString()
    $list = "$env:LOCALAPPDATA\Compitum\sessions.json"
    $key = (Get-Content $list -Raw | ConvertFrom-Json | Where-Object ToolId -eq $b).Id
    Send-Status ('{"session_id":"' + $c + '","hook_event_name":"SessionStart","source":"clear"}') "--hook $key"
    Start-Sleep -Seconds 6
    if ((Get-Content $list -Raw | ConvertFrom-Json | Where-Object Id -eq $key).ToolId -ne $b) { throw 'It follows an empty conversation' }
    Send-Status ('{"session_id":"' + $c + '","hook_event_name":"UserPromptSubmit"}') "--hook $key"
    Start-Sleep -Seconds 6
    if ((Get-Content $list -Raw | ConvertFrom-Json | Where-Object Id -eq $key).ToolId -ne $c) { throw 'It does not follow the new conversation' }
    'After /clear, the session follows the new conversation.'

    # --- 3. the question ---
    Answer-Question $p 'cancel'
    if ($p.WaitForExit(3000)) { throw 'Compitum closed after Cancel' }
    Answer-Question $p 'ok'
    if (-not $p.WaitForExit(20000)) { throw 'Compitum did not close after OK' }
}
finally { if (-not $p.HasExited) { $p.Kill() } }

Remove-Item $two -Recurse -Force
$p = Start-Compitum $one '--continue', $c
try {
    Wait-Window $p
    Start-Sleep -Seconds 5
    if ($p.HasExited) { throw 'Compitum stopped, because the folder of a session is gone' }
    if (Select-String -SimpleMatch "--resume $c" "$dir\starts.txt" -Quiet) { throw 'It started a session without its folder' }
    $null = $p.CloseMainWindow()
    if (-not $p.WaitForExit(20000)) { throw 'Compitum did not close after a session that could not start' }
}
finally { if (-not $p.HasExited) { $p.Kill() } }
'A session whose folder is gone does not stop Compitum.'

# Antigravity: the conversation that its log names is kept, so that the session can be continued.
$p = Start-Compitum $one '--open', 'Antigravity'
try {
    Wait-Window $p
    Start-Sleep -Seconds 6
    $kept = @(Get-Content "$env:LOCALAPPDATA\Compitum\sessions.json" -Raw | ConvertFrom-Json | Where-Object Client -eq 'Antigravity')
    if ($kept.ToolId -ne '11111111-2222-3333-4444-555555555555') { throw "The Antigravity session was not kept: $($kept.ToolId)" }
}
finally { if (-not $p.HasExited) { $p.Kill() } }
'An Antigravity conversation is read from its log and kept.'

# Another program uses the list of folders: Compitum starts, and starts a session, without it.
$used = [IO.File]::Open("$env:LOCALAPPDATA\Compitum\folders.txt", 'OpenOrCreate', 'Read', 'None')
$p = Start-Compitum $one '--open', 'PowerShell'
try {
    Wait-Window $p
    Start-Sleep -Seconds 5
    if ($p.HasExited) { throw 'Compitum stopped, because another program uses the list of folders' }
    $null = $p.CloseMainWindow()
    if (-not $p.WaitForExit(20000)) { throw 'Compitum asked, or did not close, with only an unused PowerShell and resting sessions' }
}
finally { if (-not $p.HasExited) { $p.Kill() }; $used.Dispose() }
'Compitum asks before it stops work, and only then.'

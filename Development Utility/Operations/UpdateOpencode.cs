// This file is vibe coded. Do not edit manually; use an AI agent to make changes.

using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Text;
using EnterpriseWebLibrary.InstallationSupportUtility;
using EnterpriseWebLibrary.InstallationSupportUtility.InstallationModel;
using Tewl.IO;

namespace EnterpriseWebLibrary.DevelopmentUtility.Operations;

class UpdateOpencode: Operation {
	private static readonly Operation instance = new UpdateOpencode();

	private const string scriptHeader = """
	                                    $ErrorActionPreference = 'Stop'
	                                    Set-StrictMode -Version Latest
	                                    $oc = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'OpenCode\opencode.exe'
	                                    function Get-InstalledVersion {
	                                        $version = & $oc --version
	                                        if ($LASTEXITCODE -ne 0 -or @($version).Count -ne 1) { throw 'Could not read the shared OpenCode version.' }
	                                        return [semver]($version.Trim() -replace '^(?:opencode\s+)?v?(?=\d)', '')
	                                    }
	                                    function Get-Release {
	                                        $release = Invoke-RestMethod 'https://opencode.ai/update/api/latest/cli/opencode'
	                                        if (!$release.active) { throw 'No active OpenCode release.' }
	                                        return $release
	                                    }
	                                    """;

	private const string checkScript = """
	                                   $installed = Get-InstalledVersion
	                                   $target = [semver](Get-Release).version
	                                   "$installed|$target|$($installed.CompareTo($target))"
	                                   """;

	private const string updateScript = """
	                                    $target = $env:EWL_UPDATE_TARGET
	                                    $work = $env:EWL_UPDATE_FOLDER
	                                    # Resolve download metadata from the official service inside the elevated process.
	                                    $release = Get-Release
	                                    if ($release.version -cne $target) { throw 'The available release changed. Rerun update-opencode.' }
	                                    $archiveName = switch ([Runtime.InteropServices.RuntimeInformation]::OSArchitecture) {
	                                        'Arm64' { 'opencode-windows-arm64.zip' }
	                                        'X64'   { 'opencode-windows-x64-baseline.zip' }
	                                        default { throw 'Unsupported Windows architecture.' }
	                                    }
	                                    $asset = $release.metadata.files.$archiveName
	                                    $uri = [uri]$asset.url
	                                    if ($uri.Scheme -ne 'https' -or $uri.Host -ne 'opencode.ai') { throw 'Unexpected release URL.' }
	                                    Write-Host "[DOWNLOAD] Staging OpenCode $target..."
	                                    $zip = Join-Path $work $archiveName
	                                    Invoke-WebRequest $uri -OutFile $zip
	                                    if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $asset.sha256) { throw 'OpenCode checksum mismatch.' }
	                                    Expand-Archive -LiteralPath $zip -DestinationPath $work
	                                    $staged = Join-Path $work 'opencode.exe'
	                                    if (!(Test-Path -LiteralPath $staged -PathType Leaf)) { throw 'Release contains no opencode.exe.' }
	                                    Write-Host '[OK] Release downloaded, verified and extracted.'

	                                    $taskId = @{ TaskPath = '\'; TaskName = 'OpenCode Server' }
	                                    $task = Get-ScheduledTask @taskId
	                                    $sid = (Get-LocalUser -Name agents).SID.Value
	                                    $userId = $task.Principal.UserId
	                                    if ($userId -ne $sid) {
	                                        try { $taskSid = ([Security.Principal.NTAccount]::new($userId)).Translate([Security.Principal.SecurityIdentifier]).Value }
	                                        catch { throw "Could not resolve OpenCode Server task account '$userId'." }
	                                        if ($taskSid -ne $sid) { throw "Unexpected OpenCode Server task account '$userId'; expected local agents." }
	                                    }
	                                    if (@($task.Actions).Count -ne 1) { throw 'Expected exactly one OpenCode Server task action.' }
	                                    $action = $task.Actions[0]
	                                    $exe = $action.Execute -replace '^"([^"]+)"$', '$1'
	                                    if ($exe -ne $oc) { throw "Unexpected OpenCode Server task executable '$exe'; expected '$oc'." }
	                                    if ($action.Arguments -ne 'serve --service --hostname 127.0.0.1 --port 45278') { throw 'Unexpected OpenCode Server task arguments.' }
	                                    if ($task.State -notin @('Ready', 'Running')) { throw "Unexpected OpenCode Server task state '$($task.State)'." }
	                                    $profilePath = (Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid").ProfileImagePath
	                                    $password = (Get-Content -LiteralPath (Join-Path $profilePath '.config\opencode\service.json') -Raw | ConvertFrom-Json).password
	                                    if (!$password) { throw 'OpenCode service credentials are missing.' }
	                                    Write-Host '[OK] Server task and service configuration found.'

	                                    $restoreRunning = $false
	                                    $oldInputMode = [Console]::TreatControlCAsInput
	                                    try {
	                                        # Handle Ctrl+C as a key until cutover so cancellation cannot interrupt restoration or cleanup.
	                                        [Console]::TreatControlCAsInput = $true
	                                        if ($task.State -eq 'Running') {
	                                            Stop-ScheduledTask @taskId
	                                            $restoreRunning = $true
	                                            $timeout = [Diagnostics.Stopwatch]::StartNew()
	                                            while ((Get-ScheduledTask @taskId).State -eq 'Running') {
	                                                if ($timeout.Elapsed.TotalSeconds -ge 30) { throw 'Timed out stopping the OpenCode Server task.' }
	                                                Start-Sleep -Milliseconds 250
	                                            }
	                                            Write-Host '[STOPPED] OpenCode Server task.'
	                                        } else { Write-Host '[OK] OpenCode Server task already stopped.' }
	                                        $lastIds = ''
	                                        while ($true) {
	                                            $ids = @(Get-CimInstance Win32_Process -Filter "Name='opencode.exe'" |
	                                                Where-Object { $_.ExecutablePath -eq $oc } | Sort-Object ProcessId | ForEach-Object ProcessId) -join ', '
	                                            if ($ids -and $ids -ne $lastIds) {
	                                                Write-Host "[WAITING] Close OpenCode clients (PIDs: $ids) to continue, or press Ctrl+C here to cancel."
	                                                Write-Host '          Cancelling keeps the installed version and restores the previous server state.'
	                                            }
	                                            while ([Console]::KeyAvailable) {
	                                                $key = [Console]::ReadKey($true)
	                                                if ($key.Key -eq 'C' -and ($key.Modifiers -band [ConsoleModifiers]::Control)) {
	                                                    Write-Host '[CANCELLED] OpenCode was not replaced.'
	                                                    exit 2
	                                                }
	                                            }
	                                            if (!$ids) { break }
	                                            $lastIds = $ids
	                                            Start-Sleep -Milliseconds 500
	                                        }
	                                        Write-Host '[OK] Shared executable is no longer in use.'
	                                        [IO.File]::Copy($staged, $oc, $true)
	                                        $restoreRunning = $false
	                                        if ((Get-InstalledVersion).ToString() -cne $target) { throw 'Installed executable does not report the target version.' }
	                                        Write-Host "[UPDATED] Shared OpenCode executable verified at $target."
	                                        Start-ScheduledTask @taskId
	                                        Write-Host '[STARTED] OpenCode Server task.'
	                                    } finally {
	                                        try {
	                                            if ($restoreRunning) {
	                                                Start-ScheduledTask @taskId
	                                                Write-Host '[RESTORED] Previously running server task started.'
	                                            }
	                                        } finally { [Console]::TreatControlCAsInput = $oldInputMode }
	                                    }

	                                    $headers = @{ Authorization = 'Basic ' + [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes('opencode:' + $password)) }
	                                    $timeout = [Diagnostics.Stopwatch]::StartNew()
	                                    do {
	                                        # Send service credentials only to the expected dedicated-account listener.
	                                        $listener = Get-NetTCPConnection -LocalAddress 127.0.0.1 -LocalPort 45278 -State Listen -ErrorAction SilentlyContinue
	                                        if (!$listener) { Start-Sleep -Milliseconds 500; continue }
	                                        $server = Get-CimInstance Win32_Process -Filter "ProcessId=$($listener.OwningProcess)"
	                                        if (!$server -or $server.ExecutablePath -ne $oc -or $server.SessionId -ne 0 -or
	                                            (Invoke-CimMethod -InputObject $server -MethodName GetOwnerSid).Sid -ne $sid) { throw 'Unexpected OpenCode server listener.' }
	                                        try {
	                                            $info = Invoke-RestMethod 'http://127.0.0.1:45278/api/info' -Headers $headers -TimeoutSec 2 -MaximumRedirection 0
	                                        } catch { $info = $null }
	                                        if ($null -ne $info) {
	                                            if ($info.version -cne $target) { throw "Server reports $($info.version); expected $target." }
	                                            Write-Host "[OK] Authenticated OpenCode Server verified at $target."
	                                            return
	                                        }
	                                        Start-Sleep -Milliseconds 500
	                                    } while ($timeout.Elapsed.TotalSeconds -lt 30)
	                                    throw 'Updated executable installed, but the authenticated server did not become ready.'
	                                    """;

	public static Operation Instance => instance;

	[ SupportedOSPlatform( "windows" ) ]
	private static void execute( IReadOnlyList<string> arguments ) {
		Console.OutputEncoding = Encoding.UTF8;
		if( Console.IsInputRedirected || Environment.UserName.EqualsIgnoreCase( "agents" ) )
			throw new Exception( "Run update-opencode interactively from your personal account." );
		using var identity = WindowsIdentity.GetCurrent();
		var elevated = new WindowsPrincipal( identity ).IsInRole( WindowsBuiltInRole.Administrator );
		if( arguments is [ "--install", var target ] && elevated ) {
			try {
				var cancelled = false;
				// Let the script handle cancellation; keep the owning DU alive to clean up its temporary directory.
				ConsoleCancelEventHandler handler = ( _, e ) => e.Cancel = true;
				Console.CancelKeyPress += handler;
				try {
					IoMethods.ExecuteWithTempFolder( folder => {
						var start = new ProcessStartInfo( getPowerShellPath(), getPowerShellArguments( updateScript ) ) { UseShellExecute = false };
						start.Environment[ "EWL_UPDATE_TARGET" ] = target;
						start.Environment[ "EWL_UPDATE_FOLDER" ] = folder;
						using var process = Process.Start( start )!;
						process.WaitForExit();
						if( process.ExitCode == 2 )
							cancelled = true;
						else if( process.ExitCode != 0 )
							throw new Exception( "Review the failed step above." );
					} );
				}
				finally {
					Console.CancelKeyPress -= handler;
				}
				Console.WriteLine( "[OK] Temporary staging folder cleaned up." );
				if( cancelled ) {
					Console.WriteLine( "[CANCELLED] Press Enter to close this window." );
					Console.ReadLine();
				}
			}
			catch( Exception e ) {
				Console.WriteLine( $"[FAILED] {e.Message} Press Enter to close this window." );
				Console.ReadLine();
				throw;
			}
			return;
		}
		if( arguments.Any() || elevated )
			throw new Exception( "Usage: ewl update-opencode (from a non-elevated personal terminal)." );
		var output = TewlContrib.ProcessTools.RunProgram( getPowerShellPath(), getPowerShellArguments( checkScript ), "", true ).Trim().Split( '|' );
		if( output.Length != 3 || !int.TryParse( output[ 2 ], out var comparison ) )
			throw new Exception( "Could not compare the installed and available OpenCode versions." );
		if( comparison >= 0 ) {
			Console.WriteLine( $"[OK] Installed OpenCode {output[ 0 ]} is {( comparison == 0 ? "current" : $"newer than {output[ 1 ]}" )}." );
			return;
		}
		Console.Write( $"OpenCode {output[ 0 ]} → {output[ 1 ]}. Continue? [y/N] " );
		if( Console.ReadLine()?.EqualsIgnoreCase( "y" ) != true ) {
			Console.WriteLine( "[CANCELLED] No changes made." );
			return;
		}
		var startInfo = new ProcessStartInfo( Environment.ProcessPath! )
			{
				UseShellExecute = true, Verb = "runas", WorkingDirectory = Environment.CurrentDirectory
			};
		if( "dotnet".EqualsIgnoreCase( Path.GetFileNameWithoutExtension( startInfo.FileName ) ) )
			startInfo.ArgumentList.Add( Assembly.GetExecutingAssembly().Location );
		foreach( var argument in new[] { "update-opencode", "--install", output[ 1 ] } )
			startInfo.ArgumentList.Add( argument );
		try {
			using var child = Process.Start( startInfo )!;
			child.WaitForExit();
			if( child.ExitCode != 0 )
				throw new Exception( "The elevated update did not complete." );
		}
		catch( Win32Exception e ) when( e.NativeErrorCode == 1223 ) {
			Console.WriteLine( "[CANCELLED] Elevation declined. No changes made." );
		}
	}

	private static string getPowerShellPath() =>
		EwlStatics.CombinePaths( Environment.GetFolderPath( Environment.SpecialFolder.ProgramFiles ), "PowerShell", "7", "pwsh.exe" );

	private static string getPowerShellArguments( string script ) =>
		"-NoLogo -NoProfile -EncodedCommand " + Convert.ToBase64String( Encoding.Unicode.GetBytes( scriptHeader + Newline + script ) );

	private UpdateOpencode() {}

	bool Operation.IsValid( Installation installation ) => installation is DevelopmentInstallation;

	void Operation.Execute( Installation installation, IReadOnlyList<string> arguments, OperationResult operationResult ) {
		if( !OperatingSystem.IsWindows() || !Environment.Is64BitProcess )
			throw new UserCorrectableException( "update-opencode requires 64-bit Windows." );
		try {
			execute( arguments );
		}
		catch( Exception e ) {
			throw new UserCorrectableException( $"OpenCode update failed: {e.Message}", e );
		}
	}
}
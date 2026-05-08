Option Strict On
Option Explicit On

Imports System.Net
Imports System.Diagnostics
Imports System.Text.RegularExpressions
Imports System.IO
Imports System.IO.Compression
Imports System.Windows.Forms
Imports System.Drawing
Imports System.Threading
' To any MS Agent program developers: This update checker only works on Windows Vista SP2 or later with .NET 4.5. Why? well 1 - the network protocol wont work on XP on older .NET versions and 2 - .NET 4.5 adds the system.io.compression which is needed for extracting the updates
Public Class Form1

    Private Const VersionUrl As String = "https://tmafe.com/ucshversion.txt"
    Private Const DownloadUrl As String = "https://tmafe.com/ucsh"
    Private Const LatestZipUrl As String = "https://tmafe.com/ucsh_latest.zip"

    Private _updateCheckFinished As Boolean = False
    Private _latestBuild As Integer = 0
    Private _currentBuild As Integer = 0
    Private _hasUpdate As Boolean = False

    Private WithEvents _checkTimer As Windows.Forms.Timer
    Private WithEvents _closeTimer As Windows.Forms.Timer

    Private WithEvents lblStatus As Label
    Private WithEvents btnInstall As Button
    Private WithEvents btnWebsite As Button
    Private WithEvents btnCancel As Button

    Private Sub Form1_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        ' TO whoever reads this. I have no clue why the updater crashes after it runs succesfully. this function I made makes it shut up
        InstallGlobalExceptionHandlers()

        Try
            If Environment.GetCommandLineArgs().Length >= 4 AndAlso
            Environment.GetCommandLineArgs()(1).Equals("/install", StringComparison.OrdinalIgnoreCase) Then

                RunElevatedInstallMode()
                Return
            End If

            _checkTimer = New Windows.Forms.Timer()
            _checkTimer.Interval = 500
            _checkTimer.Start()

        Catch
            SafeCloseNow()
        End Try
    End Sub
    Private Sub _checkTimer_Tick(sender As Object, e As EventArgs) Handles _checkTimer.Tick
        _checkTimer.Stop()
        CheckForUpdate()
    End Sub

    Private Function GetUcshExePath() As String
        Return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "UCSH.exe")
    End Function

    Private Function GetInstalledBuildNumber() As Integer
        Try
            Dim ucshExe As String = GetUcshExePath()

            If Not File.Exists(ucshExe) Then
                Return 0
            End If

            Dim info As FileVersionInfo = FileVersionInfo.GetVersionInfo(ucshExe)

            ' this checks for the build number rather than the major version/minor version/actor toolkit version (2.0.5.BUILDNUMBER for example)
            If info.FilePrivatePart > 0 Then
                Return info.FilePrivatePart
            End If

            'fallback for version text (im not sure if Im going to use this in the future
            Dim versionText As String = ""

            If Not String.IsNullOrWhiteSpace(info.FileVersion) Then
                versionText = info.FileVersion
            ElseIf Not String.IsNullOrWhiteSpace(info.ProductVersion) Then
                versionText = info.ProductVersion
            End If

            Dim m As Match = Regex.Match(versionText, "^\s*\d+\.\d+\.\d+\.(\d+)\s*$")

            If m.Success Then
                Dim build As Integer = 0

                If Integer.TryParse(m.Groups(1).Value, build) Then
                    Return build
                End If
            End If

        Catch
        End Try

        Return 0
    End Function
    Private Sub CheckForUpdate()
        Try
            _currentBuild = GetInstalledBuildNumber()
            ServicePointManager.SecurityProtocol = CType(3072, SecurityProtocolType)
            Using wc As New WebClient()
                wc.Headers.Add("User-Agent", "UCSH Update Checker")

                Dim response As String = wc.DownloadString(VersionUrl)
                response = response.Replace(ChrW(&HFEFF), "").Trim()

                Dim m As Match = Regex.Match(response, "\d+")

                If m.Success Then
                    Dim latestBuild As Integer = 0

                    If Integer.TryParse(m.Value, latestBuild) Then
                        _latestBuild = latestBuild

                        If latestBuild > _currentBuild Then
                            _hasUpdate = True
                            _updateCheckFinished = True

                            ShowUpdateUi(latestBuild)
                            Return
                        End If
                    End If
                End If
            End Using

        Catch
            ' Silent fail

        Finally
            _updateCheckFinished = True

            If Not _hasUpdate Then
                StartAutoCloseTimer()
            End If
        End Try
    End Sub

    Private Sub StartAutoCloseTimer()
        If _closeTimer IsNot Nothing Then
            Try
                _closeTimer.Stop()
            Catch
            End Try
        End If

        _closeTimer = New Windows.Forms.Timer()
        _closeTimer.Interval = 750
        _closeTimer.Start()
    End Sub

    Private Sub _closeTimer_Tick(sender As Object, e As EventArgs) Handles _closeTimer.Tick
        _closeTimer.Stop()

        If _updateCheckFinished AndAlso Not _hasUpdate Then
            Me.Close()
        End If
    End Sub

    Private Sub ShowUpdateUi(latestBuild As Integer)
        ' Only called when an update exists

        _currentBuild = GetInstalledBuildNumber()

        Dim oldCenter As Point = New Point(Me.Left + (Me.Width \ 2), Me.Top + (Me.Height \ 2))

        Me.Width = Math.Max(Me.Width, 440)
        Me.Height = Math.Max(Me.Height, 190)

        ' ok yes the enlarged window looks ugly but it just WORKS
        Me.Left = oldCenter.X - (Me.Width \ 2)
        Me.Top = oldCenter.Y - (Me.Height \ 2)

        lblStatus = New Label()
        lblStatus.Left = 20
        lblStatus.Top = 25
        lblStatus.Width = Me.ClientSize.Width - 40
        lblStatus.Height = 65
        lblStatus.AutoSize = False
        lblStatus.BackColor = Me.BackColor
        lblStatus.ForeColor = Me.ForeColor
        lblStatus.BorderStyle = BorderStyle.None
        lblStatus.TextAlign = ContentAlignment.MiddleCenter
        lblStatus.Text =
            "A new version of UCSH is available." & Environment.NewLine &
            "Current build: " & _currentBuild.ToString() & Environment.NewLine &
            "Latest build: " & latestBuild.ToString()

        btnInstall = New Button()
        btnInstall.Left = 45
        btnInstall.Top = 110
        btnInstall.Width = 120
        btnInstall.Height = 30
        btnInstall.Text = "Install Update"

        btnWebsite = New Button()
        btnWebsite.Left = 175
        btnWebsite.Top = 110
        btnWebsite.Width = 120
        btnWebsite.Height = 30
        btnWebsite.Text = "Open Website"

        btnCancel = New Button()
        btnCancel.Left = 305
        btnCancel.Top = 110
        btnCancel.Width = 90
        btnCancel.Height = 30
        btnCancel.Text = "Cancel"

        Me.Controls.Add(lblStatus)
        Me.Controls.Add(btnInstall)
        Me.Controls.Add(btnWebsite)
        Me.Controls.Add(btnCancel)

        lblStatus.BringToFront()
        btnInstall.BringToFront()
        btnWebsite.BringToFront()
        btnCancel.BringToFront()
    End Sub

    Private Sub SetUpdateUiStatus(text As String)
        If lblStatus IsNot Nothing Then
            lblStatus.Text = text
        End If
    End Sub

    Private Sub SetUpdateButtonsEnabled(enabled As Boolean)
        If btnInstall IsNot Nothing Then btnInstall.Enabled = enabled
        If btnWebsite IsNot Nothing Then btnWebsite.Enabled = enabled
        If btnCancel IsNot Nothing Then btnCancel.Enabled = enabled
    End Sub

    Private Sub btnInstall_Click(sender As Object, e As EventArgs) Handles btnInstall.Click
        Try
            SetUpdateButtonsEnabled(False)
            SetUpdateUiStatus("Downloading UCSH update...")

            Dim tempRoot As String = Path.Combine(Path.GetTempPath(), "UCSH_Update")
            Directory.CreateDirectory(tempRoot)

            Dim zipPath As String = Path.Combine(tempRoot, "ucsh_latest.zip")

            ServicePointManager.SecurityProtocol = CType(3072, SecurityProtocolType)

            Using wc As New WebClient()
                wc.Headers.Add("User-Agent", "UCSH Update Checker")
                wc.DownloadFile(LatestZipUrl, zipPath)
            End Using

            If Not File.Exists(zipPath) Then
                Throw New FileNotFoundException("The update ZIP was not downloaded.", zipPath)
            End If

            Dim targetDir As String = AppDomain.CurrentDomain.BaseDirectory.TrimEnd("\"c)

            Dim tempUpdaterPath As String = Path.Combine(
                tempRoot,
                "UCSH_Update_Elevated_" & Guid.NewGuid().ToString("N") & ".exe"
            )

            File.Copy(Application.ExecutablePath, tempUpdaterPath, True)

            SetUpdateUiStatus("Requesting administrator permission...")

            Dim psi As New ProcessStartInfo()
            psi.FileName = tempUpdaterPath
            psi.Arguments =
                "/install " &
                QuoteArg(zipPath) & " " &
                QuoteArg(targetDir)

            psi.UseShellExecute = True
            psi.Verb = "runas"

            Process.Start(psi)

            Me.Close()

        Catch ex As System.ComponentModel.Win32Exception
            SetUpdateButtonsEnabled(True)
            SetUpdateUiStatus("The update was canceled or administrator permission was not granted.")

        Catch ex As Exception
            SetUpdateButtonsEnabled(True)
            SetUpdateUiStatus("Could not install update." & Environment.NewLine & ex.Message)
        End Try
    End Sub

    Private Sub RunElevatedInstallMode()
        Try
            Dim args As String() = Environment.GetCommandLineArgs()

            Dim zipPath As String = args(2)
            Dim targetDir As String = args(3)

            If String.IsNullOrWhiteSpace(zipPath) OrElse Not File.Exists(zipPath) Then
                MessageBox.Show(
                    "The UCSH update ZIP could not be found.",
                    "UCSH Update",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                )
                Me.Close()
                Return
            End If

            If String.IsNullOrWhiteSpace(targetDir) OrElse Not Directory.Exists(targetDir) Then
                MessageBox.Show(
                    "The UCSH install directory could not be found.",
                    "UCSH Update",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                )
                Me.Close()
                Return
            End If

            KillUcshProcesses()

            ExtractZipOverwrite(zipPath, targetDir)

            MessageBox.Show(
           "The update is finished." & Environment.NewLine &
            "Please open UCSH again using your normal UCSH shortcut.",
           "UCSH Update",
    MessageBoxButtons.OK,
    MessageBoxIcon.Information
)
        Catch ex As UnauthorizedAccessException
            MessageBox.Show(
                "The updater did not have permission to replace the UCSH files.",
                "UCSH Update",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            )

        Catch ex As IOException
            MessageBox.Show(
                "The updater could not replace one or more files." & Environment.NewLine &
                "Make sure UCSH is closed before updating." & Environment.NewLine & Environment.NewLine &
                ex.Message,
                "UCSH Update",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            )

        Catch ex As Exception
            MessageBox.Show(
                "The UCSH update failed. Feel free to report this on the forums: " & Environment.NewLine & ex.Message,
                "UCSH Update",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            )

        Finally
            Me.Close()
        End Try
    End Sub

    Private Sub KillUcshProcesses()
        Dim currentPid As Integer = Process.GetCurrentProcess().Id

        For Each p As Process In Process.GetProcesses()
            Try
                If p.Id = currentPid Then
                    Continue For
                End If

                Dim procName As String = p.ProcessName

                If procName.StartsWith("UCSH", StringComparison.OrdinalIgnoreCase) Then
                    Try
                        If Not p.HasExited Then
                            p.CloseMainWindow()
                        End If
                    Catch
                    End Try

                    Try
                        p.WaitForExit(2000)
                    Catch
                    End Try

                    Try
                        If Not p.HasExited Then
                            p.Kill()
                            p.WaitForExit(3000)
                        End If
                    Catch
                    End Try
                End If

            Catch

            Finally
                Try
                    p.Dispose()
                Catch
                End Try
            End Try
        Next
    End Sub

    Private Sub ExtractZipOverwrite(zipPath As String, targetDir As String)
        Dim normalizedTargetDir As String = Path.GetFullPath(targetDir)

        If Not normalizedTargetDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) Then
            normalizedTargetDir &= Path.DirectorySeparatorChar
        End If

        Using archive As ZipArchive = ZipFile.OpenRead(zipPath)
            For Each entry As ZipArchiveEntry In archive.Entries

                If String.IsNullOrWhiteSpace(entry.FullName) Then
                    Continue For
                End If

                Dim destinationPath As String = Path.GetFullPath(Path.Combine(normalizedTargetDir, entry.FullName))

                ' Prevent ZIP path traversal
                If Not destinationPath.StartsWith(normalizedTargetDir, StringComparison.OrdinalIgnoreCase) Then
                    Throw New IOException("Unsafe file path in update ZIP: " & entry.FullName)
                End If

                If entry.FullName.EndsWith("/", StringComparison.Ordinal) OrElse
                    entry.FullName.EndsWith("\", StringComparison.Ordinal) Then

                    Directory.CreateDirectory(destinationPath)
                    Continue For
                End If

                Dim destinationFolder As String = Path.GetDirectoryName(destinationPath)

                If Not String.IsNullOrWhiteSpace(destinationFolder) Then
                    Directory.CreateDirectory(destinationFolder)
                End If

                If File.Exists(destinationPath) Then
                    File.SetAttributes(destinationPath, FileAttributes.Normal)
                End If

                entry.ExtractToFile(destinationPath, True)
            Next
        End Using
    End Sub
    Private Function QuoteArg(value As String) As String
        If value Is Nothing Then value = ""
        Return """" & value.Replace("""", ChrW(92) & """") & """"
    End Function
    Private Sub btnWebsite_Click(sender As Object, e As EventArgs) Handles btnWebsite.Click
        Try
            Process.Start(DownloadUrl)
        Catch
        End Try
    End Sub
    Private Sub btnCancel_Click(sender As Object, e As EventArgs) Handles btnCancel.Click
        Me.Close()
    End Sub

    Private Sub Form1_DoubleClick(sender As Object, e As EventArgs) Handles Me.DoubleClick
        Me.Close()
    End Sub
    Private Sub InstallGlobalExceptionHandlers()
        Try
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException)
        Catch
        End Try

        Try
            AddHandler Application.ThreadException, AddressOf Application_ThreadException
        Catch
        End Try

        Try
            AddHandler AppDomain.CurrentDomain.UnhandledException, AddressOf CurrentDomain_UnhandledException
        Catch
        End Try
    End Sub
    Private Sub Application_ThreadException(sender As Object, e As Threading.ThreadExceptionEventArgs)
        TryWriteCrashLog(e.Exception)
        SafeCloseNow()
    End Sub
    Private Sub CurrentDomain_UnhandledException(sender As Object, e As UnhandledExceptionEventArgs)
        Try
            Dim ex As Exception = TryCast(e.ExceptionObject, Exception)

            If ex IsNot Nothing Then
                TryWriteCrashLog(ex)
            End If
        Catch
        End Try

        SafeExitNow()
    End Sub
    Private Sub TryWriteCrashLog(ex As Exception)
        Try
            Dim logPath As String = Path.Combine(Path.GetTempPath(), "UCSH_Update_Crash.log")

            File.WriteAllText(
            logPath,
            DateTime.Now.ToString() & Environment.NewLine &
            ex.ToString()
        )
        Catch
        End Try
    End Sub
    Private Sub SafeCloseNow()
        Try
            Me.Close()
        Catch
            SafeExitNow()
        End Try
    End Sub
    Private Sub SafeExitNow()
        Try
            Environment.Exit(1)
        Catch
        End Try
    End Sub
End Class
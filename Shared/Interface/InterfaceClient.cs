using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Pulsar.Protocol;
using Pulsar.Protocol.Interface;
using Pulsar.Shared;
using Pulsar.Shared.Arguments;

namespace Pulsar.Interface;

public sealed class InterfaceClient(string interfacePath) : IDisposable
{
    private const int ExitTimeout = 2000;
    private const int StartupTimeout = 10000;

    // Splash updates and other calls that don't wait for the player. The launch must never
    // hang on the splash: a stuck interface gets stopped and the game starts without it.
    private const int ResponseTimeout = 10000;

    private readonly object processLock = new();

    private Process process;
    private IpcStream ipc;
    private Task<string> errorOutput;
    private bool unresponsive;

    public void ShowSplash() => Send(InterfaceOperation.SplashShow);

    public void SetSplashTitle(string title) => Send(InterfaceOperation.SplashTitle, text: title);

    public void SetSplashText(string text) => Send(InterfaceOperation.SplashText, text: text);

    public void SetSplashProgress(float? progress) =>
        Send(InterfaceOperation.SplashProgress, progress: progress);

    public void CloseSplash() => Send(InterfaceOperation.SplashClose);

    public PromptResult ShowPrompt(
        string message,
        PromptButtons buttons = PromptButtons.Ok,
        PromptIcon icon = PromptIcon.None,
        string caption = "Pulsar"
    )
    {
        PromptRequest request = new()
        {
            Caption = caption,
            Message = message,
            Buttons = buttons,
            Icon = icon,
        };

        if (Flags.Current.NoPrompt)
            LogFile.Warn($"Prompt cancelled: {message}");

        return Send(InterfaceOperation.PromptShow, prompt: request).PromptResult;
    }

    public string OpenFile(string title, string directory, FilePickerFilter[] filters)
    {
        FilePickerRequest request = new()
        {
            Title = title,
            Directory = directory,
            Filters = filters,
        };
        return Send(InterfaceOperation.FileOpen, filePicker: request).Text;
    }

    public string OpenFolder(string title)
    {
        FolderPickerRequest request = new() { Title = title };
        return Send(InterfaceOperation.FolderOpen, folderPicker: request).Text;
    }

    public string GetClipboard() => Send(InterfaceOperation.ClipboardGet).Text ?? string.Empty;

    public bool TakeEscapePressed() => Send(InterfaceOperation.EscapePressed).Value;

    public void Dispose()
    {
        lock (processLock)
            Stop();
    }

    private InterfaceResponse Send(
        InterfaceOperation operation,
        PromptRequest prompt = null,
        FilePickerRequest filePicker = null,
        FolderPickerRequest folderPicker = null,
        string text = null,
        float? progress = null
    )
    {
        // Dialog and input operations follow the splash operations.
        // NoPrompt skips them without disabling the splash.
        if (Flags.Current.NoPrompt && operation >= InterfaceOperation.PromptShow)
            return new();

        bool waitsForPlayer =
            operation
            is InterfaceOperation.PromptShow
                or InterfaceOperation.FileOpen
                or InterfaceOperation.FolderOpen;

        lock (processLock)
        {
            if (unresponsive && !waitsForPlayer)
                return new();

            try
            {
                EnsureStarted();
                InterfaceRequest request = new()
                {
                    Operation = operation,
                    Prompt = prompt,
                    FilePicker = filePicker,
                    FolderPicker = folderPicker,
                    Text = text,
                    Progress = progress,
                };

                return waitsForPlayer ? Exchange(request) : Exchange(request, ResponseTimeout);
            }
            catch (TimeoutException e) when (!waitsForPlayer)
            {
                Stop();
                unresponsive = true;
                LogFile.Error(e.Message + " Continuing without the splash screen.");
                return new();
            }
            catch
            {
                Stop();
                throw;
            }
        }
    }

    private void EnsureStarted()
    {
        if (process is not null)
        {
            if (!process.HasExited)
                return;

            Stop();
        }

        if (!File.Exists(interfacePath))
            throw new FileNotFoundException("Unable to find the Pulsar interface.", interfacePath);

        ProcessStartInfo startInfo = new()
        {
            FileName = interfacePath,
            WorkingDirectory = Path.GetDirectoryName(interfacePath),
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        try
        {
            process = new Process { StartInfo = startInfo };
            if (!process.Start())
                throw new InvalidOperationException("Unable to start the Pulsar interface.");

            errorOutput = process.StandardError.ReadToEndAsync();
            ipc = new IpcStream(
                process.StandardOutput.BaseStream,
                process.StandardInput.BaseStream
            );

            Exchange(new InterfaceRequest { Operation = InterfaceOperation.Hello }, StartupTimeout);
        }
        catch (Exception e)
        {
            string error = Stop();
            if (!string.IsNullOrWhiteSpace(error))
                throw new InvalidOperationException($"The interface process failed:\n{error}", e);

            throw;
        }
    }

    private InterfaceResponse Exchange(InterfaceRequest request, int timeout)
    {
        Task<InterfaceResponse> exchange = Task.Run(() => Exchange(request));
        Task completed = Task.WhenAny(exchange, Task.Delay(timeout)).GetAwaiter().GetResult();
        if (completed != exchange)
            throw new TimeoutException(
                $"The Pulsar interface did not answer {request.Operation} within {timeout} ms."
            );

        return exchange.GetAwaiter().GetResult();
    }

    private InterfaceResponse Exchange(InterfaceRequest request)
    {
        IpcStream connection = ipc;
        connection.Write(request);
        InterfaceResponse response =
            connection.Read<InterfaceResponse>()
            ?? throw new InvalidDataException("The Pulsar interface returned no response.");
        if (!string.IsNullOrWhiteSpace(response.Error))
            throw new InvalidOperationException(response.Error);

        return response;
    }

    private string Stop()
    {
        if (process is null)
            return null;

        Process child = process;
        Task<string> errors = errorOutput;
        process = null;
        ipc = null;
        errorOutput = null;

        try
        {
            child.StandardInput.Close();
        }
        catch (Exception e)
        {
            LogFile.Error("Failed to close Pulsar interface input: " + e);
        }

        bool exited = false;
        try
        {
            exited = child.HasExited || child.WaitForExit(ExitTimeout);
            if (!exited)
            {
                child.Kill();
                exited = child.WaitForExit(ExitTimeout);
            }
        }
        catch (Exception e)
        {
            LogFile.Error("Failed to stop Pulsar interface process: " + e);
        }

        string error = null;
        try
        {
            if (errors is not null && (errors.IsCompleted || (exited && errors.Wait(ExitTimeout))))
            {
                error = errors.GetAwaiter().GetResult();
                if (!string.IsNullOrWhiteSpace(error))
                    LogFile.Error(error);
            }
        }
        catch (Exception e)
        {
            LogFile.Error("Failed to read Pulsar interface error output: " + e);
        }

        child.Dispose();
        return error;
    }
}

// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace Infinity.DIK;

/// <summary>How the simulated blue screen paints its background.</summary>
public enum BsodBackgroundMode
{
    Solid,
    Gradient,
    Image,
}

/// <summary>The direction a gradient background runs.</summary>
public enum BsodGradientDirection
{
    Vertical,
    Horizontal,
    DiagonalDown,
    DiagonalUp,
}

/// <summary>How a background or QR image is fitted into its rectangle.</summary>
public enum BsodImageFit
{
    Stretch,
    Cover,
    Contain,
}

/// <summary>The key that ends a simulation when <see cref="BsodOptions.AllowExitCommand"/> is on.</summary>
public enum BsodExitKey
{
    Escape,
    Enter,
    Space,
    Q,
    F10,
    F12,
}

/// <summary>Modifier keys that must be held with <see cref="BsodOptions.ExitKey"/>.</summary>
[Flags]
public enum BsodExitModifiers
{
    None = 0,
    Control = 1,
    Shift = 2,
    Alt = 4,
}

/// <summary>
/// Text, timing and visual settings for a simulated blue screen. It is a plain mutable class so the same
/// instance can be edited by the Inspector, by code and by the API. It never touches the real operating
/// system display or boot configuration.
/// </summary>
public sealed class BsodOptions
{
    // ---- Text ---------------------------------------------------------
    public string Title = ":( Seu dispositivo encontrou um problema";
    public string Description = "Estamos apenas coletando algumas informações de erro e, em seguida, reiniciaremos para você.";
    public string ErrorCode = "INFINITY_ENGINE_SIMULATED_BSOD";
    public string ErrorType = "Critical Process Died";
    public string ErrorCategory = "System";
    public string DiagnosticMessage = "";
    public string TechnicalDetails = "";
    public string TroubleshootingTips = "";
    public string ExitInstructions = "Pressione ESC para fechar a simulação.";
    public string ProgressLabel = "Progresso";
    public string ProgressFormat = "{0:0}% concluído";
    public string TitleIcon = "";
    public List<string> Messages = [];
    public float MessageInterval = 2f;

    /// <summary>Compatibility alias for <see cref="Description"/>.</summary>
    public string Message
    {
        get => Description;
        set => Description = value ?? string.Empty;
    }

    /// <summary>Compatibility alias for <see cref="ErrorCode"/>.</summary>
    public string StopCode
    {
        get => ErrorCode;
        set => ErrorCode = value ?? string.Empty;
    }

    // ---- Timing and progress ------------------------------------------
    public TimeSpan Duration = TimeSpan.FromSeconds(18);
    public bool ShowProgressBar = true;
    public float ProgressStart;
    public float ProgressEnd = 100f;
    public float ProgressSpeed = 1f;
    public int BarWidth = 56;
    public int BarHeight = 10;
    public bool UseNativeWindow = true;

    // ---- Exit and input -----------------------------------------------
    public bool AllowExitCommand = true;
    public BsodExitKey ExitKey = BsodExitKey.Escape;
    public BsodExitModifiers ExitModifiers = BsodExitModifiers.None;
    public bool ShowExitHint = true;
    public bool HideCursor = true;
    public bool BlockInput = true;

    // ---- Windows bug-check details ------------------------------------
    public string BugCheckCode = "0x000000EF";
    public string BugCheckName = "CRITICAL_PROCESS_DIED";
    public string FailureText = "ntoskrnl.exe";
    public string KernelAddress = "ntoskrnl.exe+0x1a2b3c";
    public string DumpPath = @"C:\Windows\Minidump\112224-12345-01.dmp";
    public bool ShowTechnicalDetails = true;
    public bool ShowQrCode = true;
    public string QrCodeImagePath = "";
    public int QrCodeSize = 156;

    // ---- Visuals ------------------------------------------------------
    public BsodBackgroundMode BackgroundMode = BsodBackgroundMode.Gradient;
    public Color PrimaryColor = Color.FromArgb(0, 90, 184);
    public Color SecondaryColor = Color.FromArgb(0, 52, 118);
    public BsodGradientDirection GradientDirection = BsodGradientDirection.Vertical;
    public string BackgroundImagePath = "";
    public BsodImageFit BackgroundImageFit = BsodImageFit.Cover;
    public float Opacity = 1f;
    public float AnimationSpeed = 1f;
    public float FadeInSeconds;
    public float FadeOutSeconds;
    public string TitleFont = "Segoe UI Light";
    public string BodyFont = "Segoe UI";
    public string SmallFont = "Segoe UI";
    public int TitleFontSize = 96;
    public int BodyFontSize = 28;
    public int SmallFontSize = 17;
    public Color TitleColor = Color.White;
    public Color BodyColor = Color.White;
    public Color MutedColor = Color.FromArgb(205, 225, 245);
    public Color AccentColor = Color.White;
    public Color ProgressTrackColor = Color.FromArgb(12, 65, 132);
    public Color ProgressFillColor = Color.White;

    /// <summary>A copy, so a settings window can edit a draft before applying it.</summary>
    public BsodOptions Clone()
    {
        var copy = (BsodOptions)MemberwiseClone();
        copy.Messages = [.. Messages];
        return copy;
    }
}

/// <summary>
/// Plays a safe, simulated blue screen with a percentage bar. It is a normal topmost window (or a console
/// fallback), so it cannot crash the machine. Thresholds let a game trigger events at 25%, 50%, 75% and 100%.
/// The overlay closes and progress returns to zero when it reaches the end.
/// </summary>
public sealed class BsodSimulator : IDisposable
{
    private readonly BsodOptions _options;
    private readonly SynchronizationContext? _context;
    private CancellationTokenSource _cancellation = new();
    private Task? _loop;
    private BsodOverlay? _overlay;
    private readonly Stopwatch _clock = new();
    private int _nextThreshold;

    public BsodSimulator(BsodOptions? options = null)
    {
        _options = options ?? new BsodOptions();
        _context = SynchronizationContext.Current;
    }

    public BsodOptions Options => _options;

    /// <summary>Current progress from 0 to 100.</summary>
    public float Progress { get; private set; }

    /// <summary>True while the simulated blue screen is visible.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Percentages that raise <see cref="ThresholdReached"/>. Sorted ascending before use.</summary>
    public IReadOnlyList<int> Thresholds { get; set; } = [25, 50, 75, 100];

    public event Action<float>? ProgressChanged;
    public event Action<int>? ThresholdReached;
    public event Action? Completed;
    public event Action? Cancelled;

    /// <summary>Shows the overlay and starts counting in the background. Returns immediately.</summary>
    public void Start()
    {
        if (IsRunning) return;

        IsRunning = true;
        Progress = 0f;
        _nextThreshold = 0;
        _cancellation = new CancellationTokenSource();
        try
        {
            _overlay = BsodOverlay.Create(_options, this);
            _loop = Task.Run(() => Run(_cancellation.Token));
        }
        catch
        {
            IsRunning = false;
            _overlay?.Close();
            _overlay = null;
            throw;
        }
    }

    /// <summary>Closes the overlay immediately and restores progress to zero.</summary>
    public void Stop()
    {
        if (!IsRunning) return;
        try { _cancellation.Cancel(); } catch { }
    }

    private async Task Run(CancellationToken token)
    {
        double duration = Math.Max(0.1, _options.Duration.TotalSeconds);
        float speed = Math.Max(0.01f, _options.ProgressSpeed);
        float start = Math.Clamp(_options.ProgressStart, 0f, 100f);
        float end = Math.Clamp(_options.ProgressEnd, 0f, 100f);
        bool reachedEnd = false;
        _clock.Restart();
        BsodOverlay? overlay = _overlay;
        try
        {
            while (!token.IsCancellationRequested)
            {
                float normalized = (float)Math.Clamp(_clock.Elapsed.TotalSeconds / duration * speed, 0.0, 1.0);
                float progress = start + (end - start) * normalized;
                Progress = progress;
                overlay?.Update(progress);
                Raise(() => ProgressChanged?.Invoke(progress));

                int[] thresholds = [.. Thresholds];
                Array.Sort(thresholds);
                while (_nextThreshold < thresholds.Length && progress >= thresholds[_nextThreshold])
                {
                    int reached = thresholds[_nextThreshold++];
                    Raise(() => ThresholdReached?.Invoke(reached));
                }

                if (normalized >= 1f)
                {
                    reachedEnd = true;
                    break;
                }

                await Task.Delay(33, token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            Raise(() => Cancelled?.Invoke());
        }
        finally
        {
            overlay?.Close();
            if (ReferenceEquals(_overlay, overlay)) _overlay = null;
            Progress = 0f;
            IsRunning = false;
            _clock.Stop();
            if (reachedEnd) Raise(() => Completed?.Invoke());
        }
    }

    private void Raise(Action action)
    {
        if (_context != null)
        {
            try { _context.Post(_ => action(), null); return; }
            catch { }
        }
        action();
    }

    public void Dispose()
    {
        Stop();
        try
        {
            if (_loop == null || _loop.Wait(750)) _cancellation.Dispose();
        }
        catch { }
        _overlay?.Close();
        _overlay = null;
    }
}

internal abstract class BsodOverlay : IDisposable
{
    public static BsodOverlay Create(BsodOptions options, BsodSimulator owner)
        => OperatingSystem.IsWindows() && options.UseNativeWindow
            ? new Win32BsodOverlay(options, owner)
            : new ConsoleBsodOverlay(options, owner);

    public abstract void Update(float progress);
    public abstract void Close();
    public virtual void Dispose() => Close();
}

internal sealed class ConsoleBsodOverlay(BsodOptions options, BsodSimulator owner) : BsodOverlay
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    public override void Update(float progress)
    {
        try
        {
            Console.BackgroundColor = ConsoleColor.DarkBlue;
            Console.ForegroundColor = ConsoleColor.White;
            Console.Clear();
            Console.SetCursorPosition(0, 0);

            int width = Math.Max(40, Math.Min(Console.WindowWidth - 2, 100));
            Console.WriteLine(options.Title);
            Console.WriteLine();
            Console.WriteLine(options.Description);
            Console.WriteLine();

            string message = RotatingMessage();
            if (message.Length > 0)
            {
                Console.WriteLine(message);
                Console.WriteLine();
            }

            if (options.ShowProgressBar)
            {
                int filled = Math.Clamp((int)((width - 2) * progress / 100f), 0, width - 2);
                string bar = new(' ', filled);
                string empty = new(' ', Math.Max(0, width - 2 - filled));
                Console.WriteLine($"{options.ProgressLabel}: {string.Format(options.ProgressFormat, progress)}");
                Console.WriteLine($"[{bar}{empty}]");
                Console.WriteLine();
            }

            Console.WriteLine($"Código de parada: {options.ErrorCode} ({options.BugCheckName})");
            if (options.ShowExitHint && options.AllowExitCommand)
                Console.WriteLine(options.ExitInstructions);

            if (options.AllowExitCommand && Console.KeyAvailable)
            {
                ConsoleKeyInfo key = Console.ReadKey(intercept: true);
                if (MatchesExitKey(key.Key))
                    owner.Stop();
            }
        }
        catch { /* A game without a console simply has no text fallback. */ }
    }

    private string RotatingMessage()
    {
        if (options.Messages.Count == 0) return string.Empty;
        float interval = MathF.Max(0.1f, options.MessageInterval);
        int index = (int)(_clock.Elapsed.TotalSeconds / interval) % options.Messages.Count;
        return options.Messages[index] ?? string.Empty;
    }

    private bool MatchesExitKey(ConsoleKey key) => options.ExitKey switch
    {
        BsodExitKey.Escape => key == ConsoleKey.Escape,
        BsodExitKey.Enter => key == ConsoleKey.Enter,
        BsodExitKey.Space => key == ConsoleKey.Spacebar,
        BsodExitKey.Q => key == ConsoleKey.Q,
        BsodExitKey.F10 => key == ConsoleKey.F10,
        BsodExitKey.F12 => key == ConsoleKey.F12,
        _ => false,
    };

    public override void Close()
    {
        try
        {
            Console.ResetColor();
            Console.Clear();
        }
        catch { }
    }
}

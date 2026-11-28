// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Infinity.DIK;

/// <summary>
/// The Windows blue screen: a full screen topmost window painted with GDI. The window class is
/// registered once per process with a static callback, so it can be shown any number of times without
/// leaving a native pointer behind a collected delegate.
/// </summary>
internal sealed class Win32BsodOverlay : BsodOverlay
{
    private const int WmCreate = 0x0001;
    private const int WmDestroy = 0x0002;
    private const int WmClose = 0x0010;
    private const int WmPaint = 0x000F;
    private const int WmEraseBkgnd = 0x0014;
    private const int WmSetCursor = 0x0020;
    private const int WmKeyDown = 0x0100;
    private const int WmTimer = 0x0113;
    private const int WmMouseMove = 0x0200;
    private const int WmLButtonDown = 0x0201;
    private const int WmLButtonUp = 0x0202;
    private const int WmRButtonDown = 0x0204;
    private const int WmRButtonUp = 0x0205;
    private const int WmMouseWheel = 0x020A;
    private const int WmActivate = 0x0006;
    private const int VkEscape = 0x1B;
    private const int VkReturn = 0x0D;
    private const int VkSpace = 0x20;
    private const int VkQ = 0x51;
    private const int VkF10 = 0x79;
    private const int VkF12 = 0x7B;
    private const int VkControl = 0x11;
    private const int VkShift = 0x10;
    private const int VkMenu = 0x12;
    private const int SmXVirtualScreen = 76;
    private const int SmYVirtualScreen = 77;
    private const int SmCxVirtualScreen = 78;
    private const int SmCyVirtualScreen = 79;
    private const int DtLeft = 0x0000;
    private const int DtWordBreak = 0x0010;
    private const int DtNoPrefix = 0x0800;
    private const int DtSingleLine = 0x0020;
    private const int DtVCenter = 0x0004;
    private const int FwNormal = 400;
    private const int FwLight = 300;
    private const int DefaultCharset = 1;
    private const int OutDefaultPrecis = 0;
    private const int ClipDefaultPrecis = 0;
    private const int CleartypeQuality = 5;
    private const int DefaultPitch = 0;
    private const int FfDontCare = 0;
    private const int Transparent = 1;
    private const int LwaAlpha = 2;
    private const int SwShow = 5;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;
    private const uint GradientFillRectV = 1;
    private const uint GradientFillRectH = 2;
    private const int Srccopy = 0x00CC0020;
    private const int ErrorClassAlreadyExists = 1410;
    private const string ClassName = "InfinityBsodOverlay";

    private const uint WsExLayered = 0x00080000;
    private const uint WsExTopmost = 0x00000008;
    private const uint WsExToolWindow = 0x00000080;
    private const uint WsPopup = 0x80000000;
    private const uint WsVisible = 0x10000000;

    // A static delegate and a class registered once. A per-instance delegate is a native callback
    // pointer; when its object was collected after the first simulation, the next window called freed
    // thunk memory and the process died with ExecutionEngineException.
    private static readonly WindowProcDelegate s_wndProc = StaticWndProc;
    private static readonly Dictionary<nint, Win32BsodOverlay> s_windows = [];
    private static readonly object s_classLock = new();
    private static bool s_classRegistered;

    private readonly BsodOptions _options;
    private readonly BsodSimulator _owner;
    private readonly Thread _thread;
    private readonly Stopwatch _animation = Stopwatch.StartNew();
    private nint _hwnd;
    private nint _previousForeground;
    private nint _backDc;
    private nint _backBitmap;
    private nint _backPrevious;
    private int _backWidth;
    private int _backHeight;
    private volatile float _progress;
    private volatile bool _closed;
    private nint _backgroundImage;
    private nint _qrImage;
    private string _backgroundImagePath = string.Empty;
    private string _qrImagePath = string.Empty;
    private bool _cursorHidden;

    public Win32BsodOverlay(BsodOptions options, BsodSimulator owner)
    {
        _options = options;
        _owner = owner;
        EnsureClassRegistered();
        EnsureGdiplus();
        _thread = new Thread(Run) { IsBackground = true, Name = "Infinity BSOD overlay" };
        _thread.Start();
    }

    public override void Update(float progress)
    {
        if (_closed) return;
        _progress = progress;
        nint hwnd = _hwnd;
        if (hwnd != 0) InvalidateRect(hwnd, 0, false);
    }

    public override void Close()
    {
        if (_closed) return;
        _closed = true;
        nint hwnd = _hwnd;
        if (hwnd != 0) PostMessageW(hwnd, WmClose, 0, 0);
        try { _thread.Join(1500); } catch { }
    }

    private static void EnsureClassRegistered()
    {
        lock (s_classLock)
        {
            if (s_classRegistered) return;

            nint instance = GetModuleHandleW(null);
            var windowClass = new WndClassEx
            {
                Size = (uint)Marshal.SizeOf<WndClassEx>(),
                Style = 0,
                WindowProc = s_wndProc,
                ClsExtra = 0,
                WndExtra = 0,
                Instance = instance,
                Icon = 0,
                Cursor = 0,
                Background = 0,
                MenuName = null,
                ClassName = ClassName,
                IconSmall = 0,
            };

            if (RegisterClassExW(ref windowClass) == 0)
            {
                int error = Marshal.GetLastWin32Error();
                if (error != ErrorClassAlreadyExists)
                    throw new InvalidOperationException($"Could not register the simulated BSOD window (Win32 error {error}).");
            }
            s_classRegistered = true;
        }
    }

    private void Run()
    {
        try
        {
            int x = GetSystemMetrics(SmXVirtualScreen);
            int y = GetSystemMetrics(SmYVirtualScreen);
            int width = Math.Max(1, GetSystemMetrics(SmCxVirtualScreen));
            int height = Math.Max(1, GetSystemMetrics(SmCyVirtualScreen));
            _previousForeground = GetForegroundWindow();

            _hwnd = CreateWindowExW(WsExLayered | WsExTopmost | WsExToolWindow, ClassName, _options.Title,
                WsPopup | WsVisible, x, y, width, height, 0, 0, GetModuleHandleW(null), 0);
            if (_hwnd == 0) return;

            lock (s_windows) s_windows[_hwnd] = this;
            if (_closed)
            {
                DestroyWindow(_hwnd);
                _hwnd = 0;
                return;
            }

            ApplyOpacity();
            ShowWindow(_hwnd, SwShow);
            UpdateWindow(_hwnd);
            SetForegroundWindow(_hwnd);
            SetFocus(_hwnd);
            SetWindowPos(_hwnd, -1, x, y, width, height, SwpShowWindow | SwpNoActivate);
            SetTimer(_hwnd, 1, 16, 0);

            if (_options.HideCursor)
            {
                ShowCursor(false);
                _cursorHidden = true;
            }

            if (_options.BlockInput)
            {
                var clip = new Rect(x, y, x + width, y + height);
                ClipCursor(ref clip);
            }

            while (GetMessageW(out Msg message, 0, 0, 0) > 0)
            {
                TranslateMessage(ref message);
                DispatchMessageW(ref message);
            }
        }
        catch { /* A simulation must never take the host process down. */ }
        finally
        {
            RestoreInput();
            nint hwnd = _hwnd;
            _hwnd = 0;
            if (hwnd != 0)
            {
                DestroyWindow(hwnd);
                lock (s_windows) s_windows.Remove(hwnd);
            }
            ReleaseBackBuffer();
            ReleaseImage(ref _backgroundImage);
            ReleaseImage(ref _qrImage);
            if (_previousForeground != 0)
            {
                try { SetForegroundWindow(_previousForeground); } catch { }
                _previousForeground = 0;
            }
        }
    }

    private void RestoreInput()
    {
        if (_cursorHidden)
        {
            try { ShowCursor(true); } catch { }
            _cursorHidden = false;
        }
        try { ClipCursor(0); } catch { }
    }

    private void ReleaseBackBuffer()
    {
        if (_backPrevious != 0 && _backDc != 0) SelectObject(_backDc, _backPrevious);
        if (_backBitmap != 0) DeleteObject(_backBitmap);
        if (_backDc != 0) DeleteDC(_backDc);
        _backPrevious = 0;
        _backBitmap = 0;
        _backDc = 0;
        _backWidth = 0;
        _backHeight = 0;
    }

    private static nint StaticWndProc(nint hwnd, uint message, nint wParam, nint lParam)
    {
        Win32BsodOverlay? overlay;
        lock (s_windows) s_windows.TryGetValue(hwnd, out overlay);
        if (overlay != null)
            return overlay.WndProc(hwnd, message, wParam, lParam);
        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    private nint WndProc(nint hwnd, uint message, nint wParam, nint lParam)
    {
        switch (message)
        {
            case WmCreate:
                return 0;
            case WmEraseBkgnd:
                return 1;
            case WmSetCursor:
                if (_options.HideCursor)
                {
                    SetCursor(0);
                    return 1;
                }
                break;
            case WmActivate:
                if (_options.BlockInput && (int)wParam != 0)
                {
                    SetForegroundWindow(hwnd);
                    SetFocus(hwnd);
                }
                return 0;
            case WmPaint:
                try { Paint(hwnd); }
                catch { /* A failed frame must never take the host process down with it. */ }
                return 0;
            case WmTimer:
                try
                {
                    ApplyOpacity();
                    InvalidateRect(hwnd, 0, false);
                }
                catch { }
                return 0;
            case WmKeyDown:
                if (_options.AllowExitCommand && IsExitKey(wParam) && ModifiersMatch())
                {
                    _closed = true;
                    _owner.Stop();
                    return 0;
                }
                return _options.BlockInput ? 0 : DefWindowProcW(hwnd, message, wParam, lParam);
            case WmMouseMove:
            case WmLButtonDown:
            case WmLButtonUp:
            case WmRButtonDown:
            case WmRButtonUp:
            case WmMouseWheel:
                return _options.BlockInput ? 0 : DefWindowProcW(hwnd, message, wParam, lParam);
            case WmClose:
                _closed = true;
                DestroyWindow(hwnd);
                return 0;
            case WmDestroy:
                KillTimer(hwnd, 1);
                lock (s_windows) s_windows.Remove(hwnd);
                PostQuitMessage(0);
                return 0;
        }
        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    private bool IsExitKey(nint key) => _options.ExitKey switch
    {
        BsodExitKey.Escape => key == VkEscape,
        BsodExitKey.Enter => key == VkReturn,
        BsodExitKey.Space => key == VkSpace,
        BsodExitKey.Q => key == VkQ,
        BsodExitKey.F10 => key == VkF10,
        BsodExitKey.F12 => key == VkF12,
        _ => false,
    };

    private bool ModifiersMatch()
    {
        bool control = (GetKeyState(VkControl) & 0x8000) != 0;
        bool shift = (GetKeyState(VkShift) & 0x8000) != 0;
        bool alt = (GetKeyState(VkMenu) & 0x8000) != 0;
        bool wantControl = (_options.ExitModifiers & BsodExitModifiers.Control) != 0;
        bool wantShift = (_options.ExitModifiers & BsodExitModifiers.Shift) != 0;
        bool wantAlt = (_options.ExitModifiers & BsodExitModifiers.Alt) != 0;
        return control == wantControl && shift == wantShift && alt == wantAlt;
    }

    private void ApplyOpacity()
    {
        nint hwnd = _hwnd;
        if (hwnd == 0) return;

        float alpha = Math.Clamp(_options.Opacity, 0f, 1f);
        float elapsed = (float)_animation.Elapsed.TotalSeconds;
        float fadeIn = MathF.Max(0f, _options.FadeInSeconds);
        float fadeOut = MathF.Max(0f, _options.FadeOutSeconds);
        if (fadeIn > 0f) alpha *= Math.Clamp(elapsed / fadeIn, 0f, 1f);

        if (fadeOut > 0f)
        {
            float total = MathF.Max(0.1f, (float)_options.Duration.TotalSeconds / MathF.Max(0.01f, _options.ProgressSpeed));
            float remaining = MathF.Max(0f, total - elapsed);
            alpha *= Math.Clamp(remaining / fadeOut, 0f, 1f);
        }

        byte value = (byte)Math.Clamp((int)MathF.Round(alpha * 255f), 0, 255);
        SetLayeredWindowAttributes(hwnd, 0, value, LwaAlpha);
    }

    private void Paint(nint hwnd)
    {
        if (_closed) return;
        if (!GetClientRect(hwnd, out Rect rect)) return;
        int width = Math.Max(1, rect.Right - rect.Left);
        int height = Math.Max(1, rect.Bottom - rect.Top);

        nint screen = BeginPaint(hwnd, out PaintStruct paint);
        if (screen == 0) return;
        try
        {
            if (_backDc == 0 || _backWidth != width || _backHeight != height)
            {
                ReleaseBackBuffer();
                _backDc = CreateCompatibleDC(screen);
                if (_backDc != 0)
                {
                    _backBitmap = CreateCompatibleBitmap(screen, width, height);
                    if (_backBitmap != 0)
                        _backPrevious = SelectObject(_backDc, _backBitmap);
                    _backWidth = width;
                    _backHeight = height;
                }
            }

            nint dc = _backDc != 0 && _backBitmap != 0 ? _backDc : screen;
            PaintFrame(dc, width, height);
            if (dc != screen)
                BitBlt(screen, 0, 0, width, height, dc, 0, 0, Srccopy);
        }
        finally
        {
            EndPaint(hwnd, ref paint);
        }
    }

    private void PaintFrame(nint dc, int width, int height)
    {
        float phase = (float)_animation.Elapsed.TotalSeconds * MathF.Max(0.01f, _options.AnimationSpeed);
        EnsureImages();
        PaintBackground(dc, width, height, phase);

        int marginX = Math.Max(Scale(56), width / 14);
        int top = Math.Max(Scale(52), height / 9);
        int textWidth = Math.Max(Scale(280), width - marginX * 2);
        int qrSize = Math.Max(Scale(92), Math.Min(Scale(_options.QrCodeSize), height / 6));
        int qrX = width - marginX - qrSize;
        int qrY = height - Math.Max(Scale(120), height / 7) - qrSize;

        nint titleFont = CreateFontW(Scale(_options.TitleFontSize), 0, 0, 0, FwLight, 0, 0, 0, DefaultCharset,
            OutDefaultPrecis, ClipDefaultPrecis, CleartypeQuality, DefaultPitch | FfDontCare, _options.TitleFont);
        nint bodyFont = CreateFontW(Scale(_options.BodyFontSize), 0, 0, 0, FwNormal, 0, 0, 0, DefaultCharset,
            OutDefaultPrecis, ClipDefaultPrecis, CleartypeQuality, DefaultPitch | FfDontCare, _options.BodyFont);
        nint smallFont = CreateFontW(Scale(_options.SmallFontSize), 0, 0, 0, FwNormal, 0, 0, 0, DefaultCharset,
            OutDefaultPrecis, ClipDefaultPrecis, CleartypeQuality, DefaultPitch | FfDontCare, _options.SmallFont);

        try
        {
            SetBkMode(dc, Transparent);

            SetTextColor(dc, ToRgb(_options.TitleColor));
            nint previous = SelectObject(dc, titleFont);
            var titleRect = new Rect(marginX, top - Scale(14), marginX + textWidth, top + Scale(96));
            string title = string.IsNullOrEmpty(_options.TitleIcon) ? _options.Title : _options.TitleIcon + "  " + _options.Title;
            DrawTextW(dc, title, -1, ref titleRect, DtLeft | DtSingleLine | DtNoPrefix | DtVCenter);

            SelectObject(dc, bodyFont);
            SetTextColor(dc, ToRgb(_options.BodyColor));
            int messageTop = top + Scale(108);
            var messageRect = new Rect(marginX, messageTop, marginX + textWidth, messageTop + Scale(132));
            string message = _options.Description;
            string rotating = RotatingMessage(phase);
            if (rotating.Length > 0) message += "\r\n" + rotating;
            DrawTextW(dc, message, -1, ref messageRect, DtLeft | DtWordBreak | DtNoPrefix);

            int detailsTop = messageTop + Scale(146);
            if (_options.ShowTechnicalDetails)
            {
                SelectObject(dc, smallFont);
                SetTextColor(dc, ToRgb(_options.MutedColor));
                int detailsWidth = Math.Max(Scale(260), textWidth - (qrSize + Scale(36)));
                var detailsRect = new Rect(marginX, detailsTop, marginX + detailsWidth, detailsTop + Scale(190));
                DrawTextW(dc, BuildDetails(), -1, ref detailsRect, DtLeft | DtWordBreak | DtNoPrefix);

                if (_options.ShowQrCode)
                    DrawQrCode(dc, qrX, qrY, qrSize);
            }

            int barTop = height - Math.Max(Scale(118), height / 15);
            int barHeight = Math.Max(Scale(4), Scale(_options.BarHeight));
            int percent = Math.Clamp((int)Math.Round(_progress), 0, 100);

            SelectObject(dc, bodyFont);
            SetTextColor(dc, ToRgb(_options.BodyColor));
            string label;
            try { label = string.Format(_options.ProgressFormat, percent); }
            catch (FormatException) { label = $"{percent}%"; }
            if (_options.ShowProgressBar)
            {
                var percentRect = new Rect(marginX, barTop - Scale(44), marginX + textWidth - Scale(48), barTop - Scale(10));
                DrawTextW(dc, $"{_options.ProgressLabel}: {label}", -1, ref percentRect, DtLeft | DtSingleLine | DtNoPrefix);
                DrawSpinner(dc, marginX + textWidth - Scale(22), barTop - Scale(27), Scale(10), phase);

                nint track = CreateSolidBrush(ToRgb(_options.ProgressTrackColor));
                var trackRect = new Rect(marginX, barTop, marginX + textWidth, barTop + barHeight);
                FillRect(dc, ref trackRect, track);
                DeleteObject(track);

                int filled = (int)(textWidth * Math.Clamp(_progress, 0f, 100f) / 100f);
                if (filled > 0)
                {
                    nint fill = CreateSolidBrush(ToRgb(_options.ProgressFillColor));
                    var fillRect = new Rect(marginX, barTop, marginX + filled, barTop + barHeight);
                    FillRect(dc, ref fillRect, fill);
                    DeleteObject(fill);
                }
            }

            SelectObject(dc, smallFont);
            SetTextColor(dc, ToRgb(_options.MutedColor));
            int stopTop = _options.ShowProgressBar ? barTop + Scale(22) : barTop - Scale(12);
            var stopRect = new Rect(marginX, stopTop, marginX + textWidth, stopTop + Scale(26));
            DrawTextW(dc, $"Código de parada: {_options.ErrorCode}", -1, ref stopRect, DtLeft | DtSingleLine | DtNoPrefix);

            if (_options.ShowExitHint && _options.AllowExitCommand)
            {
                var hintRect = new Rect(marginX, stopTop + Scale(28), marginX + textWidth, stopTop + Scale(54));
                DrawTextW(dc, _options.ExitInstructions, -1, ref hintRect, DtLeft | DtSingleLine | DtNoPrefix);
            }

            SelectObject(dc, previous);
        }
        finally
        {
            DeleteObject(titleFont);
            DeleteObject(bodyFont);
            DeleteObject(smallFont);
        }
    }

    private string BuildDetails()
    {
        var lines = new List<string>();
        if (!string.IsNullOrEmpty(_options.ErrorType) || !string.IsNullOrEmpty(_options.ErrorCategory))
            lines.Add($"Tipo: {_options.ErrorType}  |  Categoria: {_options.ErrorCategory}");
        if (!string.IsNullOrEmpty(_options.DiagnosticMessage))
            lines.Add($"Diagnóstico: {_options.DiagnosticMessage}");
        if (!string.IsNullOrEmpty(_options.TechnicalDetails))
            lines.Add(_options.TechnicalDetails);
        if (!string.IsNullOrEmpty(_options.TroubleshootingTips))
            lines.Add($"Dicas: {_options.TroubleshootingTips}");
        if (_options.ShowTechnicalDetails)
        {
            lines.Add($"Código: {_options.BugCheckCode} ({_options.BugCheckName})");
            lines.Add($"O que falhou: {_options.FailureText}");
            lines.Add($"Kernel: {_options.KernelAddress}");
            lines.Add($"Despejo: {_options.DumpPath}");
        }
        return string.Join("\r\n", lines);
    }

    private string RotatingMessage(float phase)
    {
        if (_options.Messages.Count == 0) return string.Empty;
        float interval = MathF.Max(0.1f, _options.MessageInterval);
        int index = (int)(phase / interval) % _options.Messages.Count;
        return _options.Messages[index] ?? string.Empty;
    }

    private void PaintBackground(nint dc, int width, int height, float phase)
    {
        if (_options.BackgroundMode == BsodBackgroundMode.Image && _backgroundImage != 0)
        {
            if (DrawImageFit(dc, _backgroundImage, 0, 0, width, height, _options.BackgroundImageFit))
                return;
        }

        if (_options.BackgroundMode == BsodBackgroundMode.Solid)
        {
            nint brush = CreateSolidBrush(ToRgb(_options.PrimaryColor));
            var rect = new Rect(0, 0, width, height);
            FillRect(dc, ref rect, brush);
            DeleteObject(brush);
            return;
        }

        float breathe = 0.5f + 0.5f * MathF.Sin(phase * 0.55f);
        Color first = _options.PrimaryColor;
        Color second = _options.SecondaryColor;
        if (_options.BackgroundMode == BsodBackgroundMode.Gradient)
        {
            first = Blend(first, Color.White, breathe * 0.05f);
            second = Blend(second, Color.Black, breathe * 0.05f);
        }

        var vertices = new[]
        {
            new TRIVERTEX { X = 0, Y = 0, Red = (ushort)(first.R << 8), Green = (ushort)(first.G << 8), Blue = (ushort)(first.B << 8), Alpha = 0 },
            new TRIVERTEX { X = width, Y = height, Red = (ushort)(second.R << 8), Green = (ushort)(second.G << 8), Blue = (ushort)(second.B << 8), Alpha = 0 },
        };
        var gradient = new[] { new GradientRect { UpperLeft = 0, LowerRight = 1 } };
        bool horizontal = _options.GradientDirection is BsodGradientDirection.Horizontal or BsodGradientDirection.DiagonalUp;
        bool filled = false;
        try { filled = GradientFill(dc, vertices, 2, gradient, 1, horizontal ? GradientFillRectH : GradientFillRectV); }
        catch { }
        if (!filled)
        {
            nint brush = CreateSolidBrush(ToRgb(_options.PrimaryColor));
            var rect = new Rect(0, 0, width, height);
            FillRect(dc, ref rect, brush);
            DeleteObject(brush);
        }
    }

    private void DrawSpinner(nint dc, int centerX, int centerY, int radius, float phase)
    {
        int active = (int)(phase * 12f) % 12;
        for (int i = 0; i < 12; i++)
        {
            float angle = (i / 12f) * MathF.PI * 2f - MathF.PI * 0.5f;
            int x = centerX + (int)MathF.Round(MathF.Cos(angle) * radius);
            int y = centerY + (int)MathF.Round(MathF.Sin(angle) * radius);
            int distance = (i - active + 12) % 12;
            byte shade = distance switch { 0 => (byte)255, 1 => (byte)225, 2 => (byte)190, 3 => (byte)155, _ => (byte)110 };
            nint brush = CreateSolidBrush(Rgb(shade, shade, shade));
            nint previous = SelectObject(dc, brush);
            int dot = Math.Max(2, Scale(2));
            Ellipse(dc, x - dot, y - dot, x + dot + 1, y + dot + 1);
            SelectObject(dc, previous);
            DeleteObject(brush);
        }
    }

    private void DrawQrCode(nint dc, int x, int y, int size)
    {
        if (_qrImage != 0 && DrawImageFit(dc, _qrImage, x, y, size, size, BsodImageFit.Contain))
            return;

        const int cells = 21;
        int cell = Math.Max(1, size / cells);
        nint white = CreateSolidBrush(Rgb(255, 255, 255));
        nint black = CreateSolidBrush(Rgb(0, 0, 0));
        try
        {
            var background = new Rect(x, y, x + cell * cells, y + cell * cells);
            FillRect(dc, ref background, white);

            uint hash = 2166136261;
            foreach (char c in _options.ErrorCode)
                hash = (hash ^ c) * 16777619;
            hash ^= (uint)_options.BugCheckCode.GetHashCode();

            for (int row = 0; row < cells; row++)
            {
                for (int column = 0; column < cells; column++)
                {
                    bool finder =
                        (row < 7 && column < 7) ||
                        (row < 7 && column >= cells - 7) ||
                        (row >= cells - 7 && column < 7);
                    bool on = finder
                        ? !(row is 1 or 5 || column is 1 or 5) && !(row is >= 2 and <= 4 && column is >= 2 and <= 4)
                        : ((hash >> ((row * 3 + column) & 31)) & 1) != 0;
                    if (!on) continue;
                    var block = new Rect(x + column * cell, y + row * cell,
                        x + (column + 1) * cell, y + (row + 1) * cell);
                    FillRect(dc, ref block, black);
                }
            }
        }
        finally
        {
            DeleteObject(white);
            DeleteObject(black);
        }
    }

    private void EnsureImages()
    {
        if (!string.Equals(_backgroundImagePath, _options.BackgroundImagePath, StringComparison.OrdinalIgnoreCase))
        {
            ReleaseImage(ref _backgroundImage);
            _backgroundImagePath = _options.BackgroundImagePath ?? string.Empty;
            _backgroundImage = LoadImage(_backgroundImagePath);
        }

        if (!string.Equals(_qrImagePath, _options.QrCodeImagePath, StringComparison.OrdinalIgnoreCase))
        {
            ReleaseImage(ref _qrImage);
            _qrImagePath = _options.QrCodeImagePath ?? string.Empty;
            _qrImage = LoadImage(_qrImagePath);
        }
    }

    private static bool DrawImageFit(nint dc, nint image, int x, int y, int width, int height, BsodImageFit fit)
    {
        if (image == 0) return false;
        if (GdipGetImageWidth(image, out uint imageWidth) != 0 || GdipGetImageHeight(image, out uint imageHeight) != 0) return false;
        if (imageWidth == 0 || imageHeight == 0) return false;

        float scale = fit switch
        {
            BsodImageFit.Stretch => 1f,
            BsodImageFit.Cover => MathF.Max(width / (float)imageWidth, height / (float)imageHeight),
            _ => MathF.Min(width / (float)imageWidth, height / (float)imageHeight),
        };
        int drawWidth = Math.Max(1, (int)MathF.Round(imageWidth * scale));
        int drawHeight = Math.Max(1, (int)MathF.Round(imageHeight * scale));
        int drawX = x + (width - drawWidth) / 2;
        int drawY = y + (height - drawHeight) / 2;

        if (GdipCreateFromHDC(dc, out nint graphics) != 0) return false;
        try
        {
            GdipSetInterpolationMode(graphics, 7);
            return GdipDrawImageRectI(graphics, image, drawX, drawY, drawWidth, drawHeight) == 0;
        }
        finally
        {
            GdipDeleteGraphics(graphics);
        }
    }

    private static nint LoadImage(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path) || !s_gdiplusReady) return 0;
        return GdipCreateBitmapFromFile(path, out nint image) == 0 ? image : 0;
    }

    private static void ReleaseImage(ref nint image)
    {
        if (image == 0) return;
        try { GdipDisposeImage(image); } catch { }
        image = 0;
    }

    private int Scale(int value)
    {
        uint dpi = _hwnd != 0 ? GetDpiForWindow(_hwnd) : 96;
        if (dpi == 0) dpi = 96;
        return (int)Math.Round(value * dpi / 96.0);
    }

    private static uint Rgb(byte r, byte g, byte b) => (uint)(r | (g << 8) | (b << 16));
    private static uint ToRgb(Color color) => Rgb(color.R, color.G, color.B);
    private static Color Blend(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
        (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    // ---- GDI+ (background and QR images) ------------------------------

    private static nint s_gdiplusToken;
    private static bool s_gdiplusReady;

    private static void EnsureGdiplus()
    {
        if (s_gdiplusReady) return;
        var input = new GdiplusStartupInput { GdiplusVersion = 1 };
        if (GdiplusStartup(out s_gdiplusToken, ref input, 0) == 0)
            s_gdiplusReady = true;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GdiplusStartupInput
    {
        public uint GdiplusVersion;
        public nint DebugEventCallback;
        public int SuppressBackgroundThread;
        public int SuppressExternalCodecs;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public Rect(int left, int top, int right, int bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PaintStruct
    {
        public nint DeviceContext;
        public bool Erase;
        public Rect Paint;
        public bool Restore;
        public bool IncUpdate;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public nint Window;
        public uint Message;
        public nint WParam;
        public nint LParam;
        public uint Time;
        public int PointX;
        public int PointY;
        public uint Private;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassEx
    {
        public uint Size;
        public uint Style;
        public WindowProcDelegate WindowProc;
        public int ClsExtra;
        public int WndExtra;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public string? MenuName;
        public string? ClassName;
        public nint IconSmall;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TRIVERTEX
    {
        public int X;
        public int Y;
        public ushort Red;
        public ushort Green;
        public ushort Blue;
        public ushort Alpha;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GradientRect
    {
        public uint UpperLeft;
        public uint LowerRight;
    }

    private delegate nint WindowProcDelegate(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassExW(ref WndClassEx windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowExW(uint exStyle, string className, string windowName,
        uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hwnd, int command);

    [DllImport("user32.dll")]
    private static extern bool UpdateWindow(nint hwnd);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint hwnd);

    [DllImport("user32.dll")]
    private static extern bool InvalidateRect(nint hwnd, nint rect, bool erase);

    [DllImport("user32.dll")]
    private static extern nint BeginPaint(nint hwnd, out PaintStruct paint);

    [DllImport("user32.dll")]
    private static extern bool EndPaint(nint hwnd, ref PaintStruct paint);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(nint hwnd, out Rect rect);

    [DllImport("user32.dll")]
    private static extern int FillRect(nint dc, ref Rect rect, nint brush);

    [DllImport("gdi32.dll")]
    private static extern nint CreateSolidBrush(uint color);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint obj);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint dc);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleBitmap(nint dc, int width, int height);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint dc);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(nint destination, int x, int y, int width, int height, nint source, int sourceX, int sourceY, int rop);

    [DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint dc, nint obj);

    [DllImport("gdi32.dll")]
    private static extern int SetBkMode(nint dc, int mode);

    [DllImport("gdi32.dll")]
    private static extern uint SetTextColor(nint dc, uint color);

    [DllImport("gdi32.dll")]
    private static extern bool Ellipse(nint dc, int left, int top, int right, int bottom);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateFontW(int height, int width, int escapement, int orientation, int weight,
        uint italic, uint underline, uint strikeOut, uint charSet, uint outputPrecision, uint clipPrecision,
        uint quality, uint pitchAndFamily, string faceName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int DrawTextW(nint dc, string text, int length, ref Rect rect, int format);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern nint SetTimer(nint hwnd, nint id, uint interval, nint callback);

    [DllImport("user32.dll")]
    private static extern bool KillTimer(nint hwnd, nint id);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern int GetMessageW(out Msg message, nint hwnd, uint min, uint max);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Msg message);

    [DllImport("user32.dll")]
    private static extern nint DispatchMessageW(ref Msg message);

    [DllImport("user32.dll")]
    private static extern nint DefWindowProcW(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool PostQuitMessage(int exitCode);

    [DllImport("user32.dll")]
    private static extern nint LoadCursorW(nint instance, nint cursorName);

    [DllImport("user32.dll")]
    private static extern nint SetCursor(nint cursor);

    [DllImport("user32.dll")]
    private static extern int ShowCursor(bool show);

    [DllImport("user32.dll")]
    private static extern bool ClipCursor(ref Rect rect);

    [DllImport("user32.dll")]
    private static extern bool ClipCursor(nint rect);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hwnd);

    [DllImport("user32.dll")]
    private static extern nint SetFocus(nint hwnd);

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int key);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(nint hwnd, uint colorKey, byte alpha, int flags);

    [DllImport("user32.dll")]
    private static extern nint GetModuleHandleW(string? moduleName);

    [DllImport("msimg32.dll")]
    private static extern bool GradientFill(nint dc, TRIVERTEX[] vertices, uint vertexCount,
        GradientRect[] gradientRect, uint gradientCount, uint mode);

    [DllImport("gdiplus.dll")]
    private static extern int GdiplusStartup(out nint token, ref GdiplusStartupInput input, nint output);

    [DllImport("gdiplus.dll", CharSet = CharSet.Unicode)]
    private static extern int GdipCreateBitmapFromFile(string filename, out nint bitmap);

    [DllImport("gdiplus.dll")]
    private static extern int GdipGetImageWidth(nint image, out uint width);

    [DllImport("gdiplus.dll")]
    private static extern int GdipGetImageHeight(nint image, out uint height);

    [DllImport("gdiplus.dll")]
    private static extern int GdipCreateFromHDC(nint hdc, out nint graphics);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDeleteGraphics(nint graphics);

    [DllImport("gdiplus.dll")]
    private static extern int GdipSetInterpolationMode(nint graphics, int mode);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDrawImageRectI(nint graphics, nint image, int x, int y, int width, int height);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDisposeImage(nint image);
}

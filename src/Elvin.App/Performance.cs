using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Elvin.Core;

namespace Elvin.App;

internal readonly record struct Counters(long Ticks, long Presents, long Reads, long Covers, double Interval,
    Suppression SystemState, string? Error, int Images);

public partial class DiagnosticsWindow
{
    internal void StartPerformance(Func<Counters> read)
    {
        var process = Process.GetCurrentProcess();
        var refresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        long last = 0;
        TimeSpan cpu = default;
        Counters prior = default;
        void Sample(object? sender, EventArgs args)
        {
            if (WindowState == WindowState.Minimized) return;
            var current = read();
            string rates = "Sampling rates…";
            string resources;
            try
            {
                process.Refresh();
                var now = Stopwatch.GetTimestamp();
                var used = process.TotalProcessorTime;
                double seconds = Stopwatch.GetElapsedTime(last, now).TotalSeconds;
                if (last != 0 && seconds > 0)
                {
                    double load = (used - cpu).TotalSeconds / seconds / Environment.ProcessorCount;
                    rates = $"CPU {load:P2} · {(current.Ticks-prior.Ticks)/seconds:F1} ticks/s · {(current.Presents-prior.Presents)/seconds:F1} presentations/s\n" +
                        $"Foreground {(current.Reads-prior.Reads)/seconds:F1}/s · cover {(current.Covers-prior.Covers)/seconds:F1}/s";
                }
                (last, cpu, prior) = (now, used, current);
                resources = $"Uptime {DateTime.UtcNow-process.StartTime.ToUniversalTime():g} · {process.Threads.Count} threads · {process.HandleCount} handles\n" +
                    $"Working {process.WorkingSet64/1048576d:F1} MiB · private {process.PrivateMemorySize64/1048576d:F1} MiB · managed {GC.GetTotalMemory(false)/1048576d:F1} MiB";
            }
            catch (Win32Exception)
            {
                resources = "Process metrics unavailable";
                rates = "Rates unavailable";
            }
            string clock = current.Interval == 0 ? "Stopped" : $"{current.Interval:F0} ms";
            string system = current.SystemState == Suppression.Visible ? "Active" : current.SystemState.ToString();
            Metrics.Text = $"{resources}\n{rates}\n{current.Images} bitmaps · timer {clock} · system {system}\nLast issue: {current.Error ?? "None"}";
        }
        refresh.Tick += Sample;
        Closed += (_, _) =>
        {
            refresh.Stop();
            refresh.Tick -= Sample;
            process.Dispose();
        };
        Sample(null, EventArgs.Empty);
        refresh.Start();
    }
}

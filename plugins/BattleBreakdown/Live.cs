// Damage of the last seconds, the average it is compared with, and the best ten seconds. No game types.
using System;

namespace BattleBreakdown;

// Damage by the second, for a bit more than the last minute.
sealed class Recent
{
    internal const int Short = 10, Long = 60; // the strip, the Units table
    const int Cells = 64;
    readonly float[] cells = new float[Cells];
    int at;

    internal void Add(double now, float amount) { Move(now); cells[at % Cells] += amount; }

    void Move(double now)
    {
        int to = (int)now;
        for (int i = Math.Max(at + 1, to - Cells + 1); i <= to; i++) cells[i % Cells] = 0;
        at = Math.Max(at, to);
    }

    // The oldest second counts only for the part that is still inside, so the number glides instead of jumping.
    internal double Sum(double now, int seconds)
    {
        Move(now);
        double sum = 0;
        for (int i = 0; i < seconds && at - i >= 0; i++) sum += cells[(at - i) % Cells];
        return at >= seconds ? sum + cells[(at - seconds) % Cells] * (1 - (now - at)) : sum;
    }
}

sealed class Best { internal double Dps; internal int Wave; internal string Unit; }

sealed partial class Player
{
    internal double Fought, LastHit = double.NegativeInfinity; // seconds with a hit in the ten before them
    internal Best Best;

    internal void Hit(string unit, double now, float amount)
    {
        (Total.Recent ??= new()).Add(now, amount); (Units[unit].Recent ??= new()).Add(now, amount);
        LastHit = now;
    }

    internal void Pass(double was, double now, int wave)
    {
        if (Total.Recent == null) return;
        Fought += Math.Clamp(LastHit + Recent.Short - was, 0, now - was);
        if ((int)now == (int)was) return;
        double dps = Total.Recent.Sum((int)now, Recent.Short) / Recent.Short; // ten whole seconds, so nothing is estimated
        if (dps <= (Best?.Dps ?? 0)) return;
        string top = null; double most = 0;
        foreach (var (id, l) in Units)
            if (l.Recent?.Sum((int)now, Recent.Short) is { } d && d > most) { most = d; top = id; }
        Best = new Best { Dps = dps, Wave = wave, Unit = top ?? Report.Other };
    }
}

sealed partial class Report
{
    // Replaced on the screen when the game's font has no arrows.
    internal static void NoArrows() { Above = "up"; Below = "down"; }
    internal static string Above = "\u25B2", Below = "\u25BC";
    const double Enough = 30, Margin = .1; // seconds of fighting before there is a direction; closer than this is no difference

    Player Me { get { foreach (var p in Players.Values) if (p.Me) return p; return null; } }

    internal double Dps => Me?.Total.Recent is { } r ? r.Sum(Seconds, Recent.Short) / Recent.Short : 0;

    // The average of that same number over the time it was not zero, so quiet time between waves does not lower it.
    internal double Average(Player p) => p.Fought > 0 ? p.Total.Damage / p.Fought : 0;

    internal int Trend
    {
        get
        {
            double now = Dps;
            if (now <= 0 || Me.Fought < Enough) return 0;
            double usual = Average(Me);
            return now > usual * (1 + Margin) ? 1 : now < usual * (1 - Margin) ? -1 : 0;
        }
    }

    string LivePart() => $"{N(Dps)} dps" + Trend switch { 1 => " " + Above, -1 => " " + Below, _ => "" };

    // Empty for reports saved before this was counted.
    internal string Pace(Func<string, string> name) => Me is { Best: { } b } me
        ? $"You: {N(Average(me))} damage per second while fighting. Best 10 seconds: {N(b.Dps)} per second{(LastStand ? $" in wave {b.Wave}" : "")}, mostly {Show(b.Unit, name)}."
        : "";
}

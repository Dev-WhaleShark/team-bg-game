using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace CheeseStorm
{
    // 시험 기록은 방장 메모리에만 쌓고, 지도에서 저장을 선택했을 때만 CSV로 내보낸다.
    public sealed class SessionRecord
    {
        const string Header = "session,seconds,event,workers,slot,area,tool,linked,width,work_seconds,team_mg,actual_mg,power,blade";
        readonly string key = Guid.NewGuid().ToString("N").Substring(0, 10);
        readonly StringBuilder data = new StringBuilder(Header + "\n");
        readonly float[] active = new float[4];
        readonly int[] previous = new int[4];
        readonly bool[] aimed = new bool[4], scooped = new bool[4];
        readonly StormWorld world;
        int lastTier, nextSecond = 1, round;

        public SessionRecord(StormWorld world)
        {
            this.world = world;
            world.Ordered += OnOrder;
            round = world.Round;
            Line(0, "start");
        }

        public void Stop() => world.Ordered -= OnOrder;

        void OnOrder(int id, Order order, int arg)
        {
            if (round != world.Round)
            {
                round = world.Round;
                Array.Clear(active, 0, 4);
                Array.Clear(aimed, 0, 4);
                Array.Clear(scooped, 0, 4);
                Array.Clear(previous, 0, 4);
                nextSecond = 1;
                lastTier = 0;
            }
            Line(id, order.ToString());
        }

        public void Observe(float dt)
        {
            for (int i = 0; i < 4; i++)
            {
                var p = world.Mice[i];
                if (!p.Here) continue;
                if (p.Working) active[i] += dt;
                if (!aimed[i] && (p.Working || p.Aim != Vector2.up))
                {
                    aimed[i] = true;
                    Line(i, "first_aim");
                }
                if (!scooped[i] && p.Collected > 0)
                {
                    scooped[i] = true;
                    Line(i, "first_scoop");
                }
                if (world.Time >= nextSecond && p.Collected != previous[i])
                {
                    Line(i, "work");
                    previous[i] = p.Collected;
                }
            }
            if (world.Tier > lastTier) Line(0, "unlock_" + Tool.All[world.Tier].Key);
            lastTier = world.Tier;
            if (world.Time >= nextSecond) ++nextSecond;
        }

        void Line(int i, string action)
        {
            var m = world.Mice[i];
            data.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0}-{1},{2:F2},{3},{4},{5},{6},{7},{8},{9:F2},{10:F2},{11},{12},{13},{14}",
                key, round, world.Time, action, world.Online, i + 1, Town.Areas[m.Area].Name,
                Tool.All[m.Gear].Name, m.Partners, m.Span, active[i], world.Gathered, m.Collected, m.Power, m.Blade));
        }

        public string Export()
        {
            for (int i = 0; i < 4; ++i) if (world.Mice[i].Here) Line(i, "export");
            string dir = Path.Combine(Application.persistentDataPath, "CheeseStorm");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "session-" + key + ".csv");
            File.WriteAllText(path, data.ToString(), new UTF8Encoding(true));
            return path;
        }
    }
}

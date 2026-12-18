using System;
using UnityEngine;

namespace CheeseStorm
{
    public sealed partial class StormWorld
    {
        readonly int[] cells = new int[Town.CellCount];
        readonly int[,] requests = new int[Slots, Town.CellCount];
        readonly int[,] history = new int[Slots, 10];
        readonly long[] fraction = new long[Slots];
        readonly int[] awarded = new int[Slots];
        float clock;
        int tick;

        public bool Contains(int mask, Vector2 cell)
        {
            for (int i = 0; i < Slots; ++i)
            {
                if ((mask & (1 << i)) == 0) continue;
                var p = Mice[i];
                if (p.Covers(cell) && Town.Clear(p.Position, cell)) return true;
                for (int j = i + 1; j < Slots; ++j)
                {
                    if ((mask & (1 << j)) == 0 || !Taut(i, j)) continue;
                    var q = Mice[j];
                    if (Between(p, q, cell) && Town.Clear(p.Position, cell) && Town.Clear(q.Position, cell))
                        return true;
                }
            }
            return false;
        }

        // 한 틱의 시작 잔량으로 모든 그룹이 먼저 요청한다. 겹친 칸의 상한은 정산 때 한 번만 적용한다.
        void Collect()
        {
            Array.Clear(requests, 0, requests.Length);
            Array.Clear(awarded, 0, awarded.Length);
            int handled = 0;
            for (int i = 0; i < Slots; ++i)
            {
                var p = Mice[i];
                p.LastTick = 0;
                if (!p.Here || !p.Working || (handled & (1 << i)) != 0) continue;
                handled |= p.Group;
                int budget = Budget(p.Group);
                if (p.Residue) Residue(i, budget);
                else Distribute(i, budget);
            }

            if (handled != 0)
            {
                int before = Gathered;
                for (int zone = 0; zone < Town.Areas.Length; ++zone)
                {
                    var d = Town.Areas[zone];
                    if (Remaining[zone] == 0) continue;
                    for (int c = d.First; c < d.End; ++c)
                    {
                        if (Cheese[c] == 0) continue;
                        int sum = 0;
                        for (int i = 0; i < Slots; ++i) sum += requests[i, c];
                        if (sum == 0) continue;
                        int taken = Mathf.Min(Cheese[c], sum);
                        Cheese[c] -= (ushort)taken;
                        Gathered += taken;
                        Remaining[zone] -= taken;
                        if (Started[zone] < 0) Started[zone] = Mathf.Max(0, Time - Interval);
                        if (Remaining[zone] == 0) Finished[zone] = Time;
                        for (int i = 0; i < Slots && sum > 0; ++i)
                        {
                            int request = requests[i, c];
                            if (request == 0) continue;
                            int share = (int)((long)taken * request / sum);
                            awarded[i] += share;
                            taken -= share;
                            sum -= request;
                        }
                    }
                }
                if (before != Gathered) ++Revision;
            }
            for (int i = 0; i < Slots; ++i)
            {
                if (awarded[i] <= 0) continue;
                int left = Mice[i].Partners;
                for (int j = 0; j < Slots; ++j)
                {
                    if ((Mice[i].Group & (1 << j)) == 0) continue;
                    int part = awarded[i] / left--;
                    Mice[j].LastTick = part;
                    Mice[j].Collected += part;
                    awarded[i] -= part;
                }
            }
            for (int i = 0; i < Slots; ++i)
            {
                var p = Mice[i];
                p.Rate += p.LastTick - history[i, tick];
                history[i, tick] = p.LastTick;
            }
            tick = (tick + 1) % 10;
        }

        int Budget(int group)
        {
            int total = 0;
            int bonus = MouseState.Count(group) > 1 ? 115 : 100;
            for (int i = 0; i < Slots; ++i)
            {
                if ((group & (1 << i)) == 0) continue;
                var p = Mice[i];
                int grams = Mathf.Max(Tool.All[p.Gear].Grams, Tool.All[Tier].Grams * 4 / 5);
                // 초당 g을 틱당 mg으로 바꾼 뒤 세 백분율을 곱한다. 1 mg 미만은 개인별로 이월한다.
                long units = grams * 100L * (100 + p.Power * 5) * PopulationFactor * bonus + fraction[i];
                total += (int)(units / 1000000);
                fraction[i] = units % 1000000;
            }
            return total;
        }

        void Distribute(int owner, int budget)
        {
            int count = 0;
            var p = Mice[owner];
            foreach (var d in Town.Areas)
            {
                for (int c = d.First; c < d.End; ++c)
                    if (Cheese[c] > 0 && Contains(p.Group, d.Center(c))) cells[count++] = c;
            }
            // 남은 양이 균등 배분값보다 작은 칸을 비우고 나머지 칸에 초과분을 돌린다.
            while (budget > 0 && count > 0)
            {
                int share = budget / count, extra = budget % count, keep = 0;
                for (int j = 0; j < count; ++j)
                {
                    int c = cells[j], free = Cheese[c] - requests[owner, c];
                    int take = Mathf.Min(free, share + (j < extra ? 1 : 0));
                    requests[owner, c] += take;
                    budget -= take;
                    if (take < free) cells[keep++] = c;
                }
                count = keep;
            }
        }

        void Residue(int owner, int budget)
        {
            var p = Mice[owner];
            var d = Town.Areas[p.Area];
            while (budget > 0)
            {
                int closest = -1;
                float distance = float.MaxValue;
                for (int c = d.First; c < d.End; ++c)
                {
                    if (Cheese[c] <= requests[owner, c]) continue;
                    float sq = (d.Center(c) - p.Position).sqrMagnitude;
                    if (sq < distance) { closest = c; distance = sq; }
                }
                if (closest < 0) break;
                int n = Mathf.Min(Cheese[closest], budget);
                requests[owner, closest] = n;
                budget -= n;
            }
        }

        public bool Restored(int bench)
        {
            if (bench == 0) return Remaining[0] == 0;
            var d = Town.Areas[3];
            Vector2 center = Town.Benches[bench];
            for (int z = (int)center.y - 4; z < center.y + 4; ++z)
                for (int x = (int)center.x - 6; x < center.x + 6; ++x)
                    if (Cheese[d.Index(x, z)] > 0) return false;
            return true;
        }
    }
}

using System;
using UnityEngine;

namespace CheeseStorm
{
    public sealed partial class StormWorld
    {
        readonly ushort[,] requests = new ushort[Slots, SampleCount];
        readonly int[] touched = new int[SampleCount], active = new int[SampleCount];
        readonly bool[] queued = new bool[SampleCount];
        readonly int[,] history = new int[Slots, 10];
        readonly long[] fraction = new long[Slots];
        readonly int[] awarded = new int[Slots], planned = new int[Slots];
        int touchedCount;
        float clock;
        int tick;

        // 모든 그룹이 같은 초기 표면을 본 다음 겹친 요청에만 한 번 상한을 적용한다.
        void Collect()
        {
            Array.Clear(awarded, 0, awarded.Length);
            Array.Clear(planned, 0, planned.Length);
            int handled = 0;
            for (int i = 0; i < Slots; ++i)
            {
                var p = Mice[i];
                p.LastTick = 0;
                if (!p.Here || !p.Working || (handled & (1 << i)) != 0) continue;
                handled |= p.Group;
                int budget = planned[i] = Budget(p.Group);
                if (p.Residue) Residue(i, budget);
                else Distribute(i, budget);
            }
            if (touchedCount > 0)
            {
                Settle();
                // 같은 점을 동시에 퍼서 상한에 걸린 경우 남은 출력은 아직 닿는 눈에만 쓴다.
                // 전진 보너스는 실제로 밀어낸 양만 인정하고, 다른 곳의 출력으로 옮기지 않는다.
                for (int i = 0; i < Slots; ++i)
                {
                    int spare = planned[i] - awarded[i];
                    if (spare <= 0) continue;
                    if (Mice[i].Residue) Residue(i, spare);
                    else Distribute(i, spare);
                    Settle();
                }
                ++Revision;
            }
            for (int i = 0; i < Slots; i++)
            {
                var p = Mice[i];
                strokes[i] = p.Here && p.Working && !p.Residue ? new Stroke(p.Position, p.Aim) : default;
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

        void Settle()
        {
            for (int t = 0; t < touchedCount; ++t)
            {
                int sample = touched[t], cell = sample / Samples, area = 0;
                while (cell >= Town.Areas[area].End) ++area;
                queued[sample] = false;
                int sum = 0;
                for (int i = 0; i < Slots; ++i) sum += requests[i, sample];
                int taken = Mathf.Min(snow[sample], sum);
                snow[sample] -= (ushort)taken;
                Cheese[cell] -= (ushort)taken;
                Gathered += taken;
                Remaining[area] -= taken;
                if (Started[area] < 0) Started[area] = Mathf.Max(0, Time - Interval);
                if (Remaining[area] == 0) Finished[area] = Time;
                for (int i = 0; i < Slots && sum > 0; ++i)
                {
                    int request = requests[i, sample];
                    if (request == 0) continue;
                    requests[i, sample] = 0;
                    int share = taken * request / sum;
                    awarded[i] += share;
                    taken -= share;
                    sum -= request;
                }
            }
            touchedCount = 0;
        }

        int Budget(int group)
        {
            int total = 0;
            int bonus = MouseState.Count(group) > 1 ? 115 : 100;
            for (int i = 0; i < Slots; ++i)
            {
                if ((group & (1 << i)) == 0) continue;
                var p = Mice[i];
                int grams = BaseRate(p);
                // 초당 g을 틱당 mg으로 바꾼 뒤 세 백분율을 곱한다. 1 mg 미만은 개인별로 이월한다.
                long units = grams * 100L * p.PowerPercent * PopulationFactor * bonus + fraction[i];
                total += (int)(units / 1000000);
                fraction[i] = units % 1000000;
            }
            return total;
        }

        void RequestSnow(int owner, int index, int amount)
        {
            if (amount == 0) return;
            requests[owner, index] += (ushort)amount;
            if (queued[index]) return;
            touched[touchedCount++] = index;
            queued[index] = true;
        }

        void Distribute(int owner, int budget)
        {
            var selected = SelectSnow(Mice[owner].Group, true);
            int count = 0, total = 0;
            for (int i = 0; i < selected.Count; ++i)
            {
                int k = selected.Points[i];
                int weight = selected.Weight[k];
                if (weight == Selection.Pushed) RequestSnow(owner, k, snow[k]);
                else
                {
                    active[count++] = k;
                    total += weight;
                }
            }
            // 누적 비율로 1mg 단위까지 나눈다. 얕은 곳에 남은 몫은 같은 범위 안에서 다시 분배한다.
            while (budget > 0 && count > 0)
            {
                int keep = 0, next = 0, pass = budget;
                long carry = 0;
                for (int j = 0; j < count; ++j)
                {
                    int k = active[j], free = snow[k] - requests[owner, k];
                    int weight = selected.Weight[k];
                    carry += (long)pass * weight;
                    int take = Mathf.Min(free, (int)(carry / total));
                    carry %= total;
                    RequestSnow(owner, k, take);
                    budget -= take;
                    if (take == free) continue;
                    next += weight;
                    active[keep++] = k;
                }
                total = next;
                count = keep;
            }
        }

        void Residue(int owner, int budget)
        {
            var p = Mice[owner];
            var d = Town.Areas[p.Area];
            // 마지막 0.5%는 가장 가까운 잔설부터. 같은 구획 안에 떨어져 남은 조각도 한 번에 찾는다.
            int count = 0;
            for (int c = d.First; c < d.End; ++c)
                if (Cheese[c] > 0) active[count++] = c;
            while (budget > 0 && count > 0)
            {
                int best = 0;
                float nearest = float.MaxValue;
                for (int i = 0; i < count; ++i)
                {
                    float distance = (d.Center(active[i]) - p.Position).sqrMagnitude;
                    if (distance < nearest) { best = i; nearest = distance; }
                }
                int start = active[best] * Samples;
                active[best] = active[--count];
                for (int k = start; k < start + Samples && budget > 0; k++)
                {
                    int amount = Mathf.Min(snow[k], budget);
                    RequestSnow(owner, k, amount);
                    budget -= amount;
                }
            }
        }

        int DoorMass(int house)
        {
            int left = 0;
            for (int i = 0; i < Town.WalkCells; i++) left += Cheese[Town.WalkCell(house, i)];
            return left;
        }

        static int DoorCapacity(int house) => Town.WalkCells * Town.Areas[Town.Road(house)].PerCell;

        public float DoorSnow(int house) => DoorMass(house) / (float)DoorCapacity(house);

        public double DoorPercent(int house)
        {
            // mg 정수로 먼저 0.1% 단위까지 계산한다. 남은 눈이 있으면 100%를 표시하지 않는다.
            int total = DoorCapacity(house);
            return ((total - DoorMass(house)) * 1000L / total) / 10d;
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

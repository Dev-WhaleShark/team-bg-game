using System;
using Unity.Netcode;
using UnityEngine;

namespace CheeseStorm
{
    // 가득 찼거나 비운 1m 구간은 2바이트, 발자국이 아니라 실제로 파인 구간만 32바이트를 더 보낸다.
    public struct SnowPatch : INetworkSerializable, IEquatable<SnowPatch>
    {
        ushort amount;
        ulong a, b, c, d;

        public int Mass(District district) => amount == ushort.MaxValue ? district.PerCell : amount;

        public SnowPatch(StormWorld world, District district, int cell)
        {
            amount = world.Cheese[cell];
            if (amount == district.PerCell) amount = ushort.MaxValue;
            a = b = c = d = 0;
            if (amount == 0 || amount == ushort.MaxValue) return;
            int start = cell * StormWorld.Samples;
            a = Pack(world, district, start);
            b = Pack(world, district, start + 16);
            c = Pack(world, district, start + 32);
            d = Pack(world, district, start + 48);
        }

        static ulong Pack(StormWorld world, District district, int start)
        {
            ulong row = 0;
            for (int i = 0; i < 16; ++i)
            {
                int value = world.SnowMass(start + i);
                if (value == 0) continue;
                int step = (value * (15 * StormWorld.Samples) + district.PerCell / 2) / district.PerCell;
                row |= (ulong)Mathf.Clamp(step, 1, 15) << (4 * i);
            }
            return row;
        }

        internal int Level(int offset)
        {
            ulong row = offset < 16 ? a : offset < 32 ? b : offset < 48 ? c : d;
            return (int)((row >> ((offset % 16) * 4)) & 15);
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref amount);
            if (amount == 0 || amount == ushort.MaxValue)
            {
                a = b = c = d = 0;
                return;
            }
            serializer.SerializeValue(ref a);
            serializer.SerializeValue(ref b);
            serializer.SerializeValue(ref c);
            serializer.SerializeValue(ref d);
        }

        public bool Equals(SnowPatch other) => amount == other.amount && a == other.a &&
            b == other.b && c == other.c && d == other.d;
    }

    public sealed partial class StormWorld
    {
        // 방장만 원본 mg으로 정산한다. 참가자는 모양을 16단계로 받아 빈 지점과 구간 총량을 보존한다.
        public void ReadSnow(District d, int cell, SnowPatch patch)
        {
            int area = AreaOf(d);
            surfaces[area]?.Invalidate();
            for (int i = 0; i < walks.Length; i++)
                if (Town.Road(i) == area) walks[i]?.Invalidate();
            int mass = patch.Mass(d);
            Cheese[cell] = (ushort)mass;
            int first = cell * Samples;
            if (mass == 0 || mass == d.PerCell)
            {
                for (int i = first; i < first + Samples; ++i)
                    snow[i] = mass == 0 ? (ushort)0 : (ushort)Capacity(d, i);
                return;
            }
            int difference = mass, room = 0, removable = 0;
            for (int i = 0; i < Samples; ++i)
            {
                int k = first + i;
                int level = patch.Level(i);
                int capacity = Capacity(d, k);
                int value = (level * capacity + 7) / 15;
                snow[k] = (ushort)value;
                if (level == 0) continue;
                difference -= value;
                room += capacity - value;
                removable += value - 1;
            }
            int total = difference > 0 ? room : removable;
            for (int k = first; k < first + Samples && difference != 0 && total > 0; ++k)
            {
                if (snow[k] == 0) continue;
                int free = difference > 0 ? Capacity(d, k) - snow[k] : snow[k] - 1;
                int delta = (int)((long)difference * free / total);
                snow[k] = (ushort)(snow[k] + delta);
                total -= free;
                difference -= delta;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneLastTime
{
    public static class PlayerProgression
    {
        public enum Skill { Speed, Damage, AttackSpeed, Health, Armor, DoubleJump }
        [Serializable] private sealed class SaveData
        {
            public int coins, xp, points, medicine;
            public int level = 1;
            public int[] ranks = new int[6];
            public List<string> collected = new List<string>();
            public List<string> rewards = new List<string>();
        }
        private const string SaveKey = "journey_progression_v1";
        private static SaveData data;
        public static event Action Changed;
        public static event Action LeveledUp;
        private static SaveData Data
        {
            get
            {
                if (data == null)
                {
                    try { data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey, "")); }
                    catch (ArgumentException) { data = null; }
                    if (data == null) data = new SaveData();
                    data.level = Mathf.Max(1, data.level);
                    data.coins = Mathf.Max(0, data.coins);
                    data.points = Mathf.Max(0, data.points);
                    data.xp = Mathf.Max(0, data.xp);
                    if (data.ranks == null || data.ranks.Length != 6) data.ranks = new int[6];
                    if (data.collected == null) data.collected = new List<string>();
                    if (data.rewards == null) data.rewards = new List<string>();
                    bool capped = false;
                    for (int i = 0; i < 6; i++)
                    {
                        int oldRank = data.ranks[i];
                        int cap = i == (int)Skill.DoubleJump ? 1 : 3;
                        data.ranks[i] = Mathf.Clamp(oldRank, 0, cap);
                        if (oldRank > cap)
                        {
                            // Refund every removed tier: regular ranks cost their tier; double jump started at 2.
                            for (int rank = cap + 1; rank <= Mathf.Min(oldRank, 5); rank++)
                                data.points += i == (int)Skill.DoubleJump ? Mathf.Max(2, rank) : rank;
                            capped = true;
                        }
                    }
                    if (capped)
                    {
                        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
                        PlayerPrefs.Save();
                    }
                }
                return data;
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reload() { data = null; Changed = null; LeveledUp = null; }
        public static int Coins => Data.coins;
        public static int Medicine => Data.medicine;
        public static int Points => Data.points;
        public static int Level => Data.level;
        public static int XP => Data.xp;
        public static int XPNeeded => 100 + (Level - 1) * 25;
        public static int Rank(Skill skill) => Data.ranks[(int)skill];
        public static int MaxRank(Skill skill) => skill == Skill.DoubleJump ? 1 : 3;
        public static int Cost(Skill skill) => skill == Skill.DoubleJump ? 2 : Rank(skill) + 1;
        public static int SkillBonus(Skill skill, int rank)
        {
            rank = Mathf.Clamp(rank, 0, MaxRank(skill));
            switch (skill)
            {
                case Skill.Speed: return rank * 12;
                case Skill.Damage: return rank == 3 ? 11 : rank == 2 ? 6 : rank == 1 ? 2 : 0;
                case Skill.AttackSpeed: return rank == 3 ? 35 : rank == 2 ? 20 : rank == 1 ? 8 : 0;
                case Skill.Armor: return rank == 3 ? 50 : rank == 2 ? 30 : rank == 1 ? 12 : 0;
                case Skill.Health: return rank * 20;
                default: return rank;
            }
        }
        public static float SpeedMultiplier => 1f + SkillBonus(Skill.Speed, Rank(Skill.Speed)) / 100f;
        public static float AttackSpeedMultiplier => 1f + SkillBonus(Skill.AttackSpeed, Rank(Skill.AttackSpeed)) / 100f;
        public static int HealthBonus => SkillBonus(Skill.Health, Rank(Skill.Health));
        public static int SwordDamage(int basic) => basic * 10 + SkillBonus(Skill.Damage, Rank(Skill.Damage));
        public static int IncomingDamage(int basic) => basic <= 0 ? 0 : Mathf.Max(1, Mathf.CeilToInt(basic * (1f - SkillBonus(Skill.Armor, Rank(Skill.Armor)) / 100f)));
        public static bool HasDoubleJump => Rank(Skill.DoubleJump) > 0;
        public static int SpentSkillPoints
        {
            get
            {
                int total = 0;
                for (int i = 0; i < Data.ranks.Length; i++)
                {
                    int rank = Data.ranks[i];
                    total += i == (int)Skill.DoubleJump ? rank * 2 : rank * (rank + 1) / 2;
                }
                return total;
            }
        }

        public static int ResetSkills()
        {
            int refund = SpentSkillPoints;
            if (refund == 0) return 0;
            Array.Clear(Data.ranks, 0, Data.ranks.Length);
            Data.points += refund;
            Save();
            return refund;
        }

        private static void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
        public static void Reset()
        {
            data = new SaveData();
            Save();
        }
        public static bool WasCollected(string id) => Data.collected.Contains(id);
        public static bool CollectCoin(string id, int value)
        {
            if (string.IsNullOrEmpty(id) || WasCollected(id)) return false;
            Data.collected.Add(id);
            Data.coins += Mathf.Max(1, value);
            Save();
            return true;
        }
        public static bool CollectMedicine(string id)
        {
            if (string.IsNullOrEmpty(id) || WasCollected(id)) return false;
            Data.collected.Add(id);
            Data.medicine++;
            Save();
            return true;
        }
        public static bool UseMedicine()
        {
            if (Data.medicine <= 0) return false;
            Data.medicine--;
            Save();
            return true;
        }
        public static bool BuyMedicine(int price)
        {
            if (price <= 0 || Coins < price) return false;
            Data.coins -= price;
            Data.medicine++;
            Save();
            return true;
        }

        public static bool Exchange(int price)
        {
            if (price <= 0 || Coins < price) return false;
            Data.coins -= price;
            Data.points++;
            Save();
            return true;
        }
        public static bool Buy(Skill skill)
        {
            int cost = Cost(skill);
            if (Rank(skill) >= MaxRank(skill) || Points < cost) return false;
            Data.points -= cost;
            Data.ranks[(int)skill]++;
            Save();
            return true;
        }
        public static void AwardXP(int amount, string rewardId)
        {
            if (amount <= 0 || string.IsNullOrEmpty(rewardId) || Data.rewards.Contains(rewardId)) return;
            Data.rewards.Add(rewardId);
            Data.xp += amount;
            bool levelUp = false;
            while (Data.xp >= XPNeeded)
            {
                Data.xp -= XPNeeded;
                Data.level++;
                Data.points++;
                levelUp = true;
            }
            Save();
            if (levelUp) LeveledUp?.Invoke();
        }
    }
}

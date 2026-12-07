using System;

namespace Nendo.Core
{
    /// <summary>
    /// 数値の表（設計書の表と同じ並び）。中身は Resources/tuning.json から読む（R-TECH-09）。
    /// ここの初期値は使わない。テストで、json に全部の値があることを確かめる。
    /// </summary>
    [Serializable]
    public class Tuning
    {
        public PlayerTuning player = new PlayerTuning();
        public ClayTuning clay = new ClayTuning();
        public KneadTuning knead = new KneadTuning();
        public AimTuning aim = new AimTuning();
        public ToolTuning[] tools = new ToolTuning[0];
        public EnemyTuning[] enemies = new EnemyTuning[0];

        public ToolTuning Tool(string id)
        {
            foreach (var t in tools) if (t.id == id) return t;
            throw new ArgumentException("tool not found: " + id);
        }

        public EnemyTuning Enemy(string id)
        {
            foreach (var e in enemies) if (e.id == id) return e;
            throw new ArgumentException("enemy not found: " + id);
        }
    }

    [Serializable]
    public class PlayerTuning
    {
        public float walkSpeed;
        public float kneadWalkSpeed;
        public float jumpHeight;
        public int hearts;
        public float invincibleSeconds;
        public float staggerSeconds;
        public float fallBelowRegionMin;
        public float tumbleImpulse;
        public float capsuleHeight;
        public float capsuleRadius;
    }

    [Serializable]
    public class ClayTuning
    {
        public int max;
        public int scoopAmount;
        public float scoopSeconds;
        public int puddleAmount;
        public float puddleRefillSeconds;
        public int[] sizeCost = new int[0];       // 小・中・大
        public float brokenReturnRatio;
    }

    [Serializable]
    public class KneadTuning
    {
        public float timeScale;
        public float secondsToMedium;
        public float secondsToLarge;
        public float maxRealSeconds;
        public float selectDeadzonePx;
        public float buildSeconds;
    }

    [Serializable]
    public class AimTuning
    {
        public float range;
        public float halfAngleDeg;
    }

    [Serializable]
    public class ToolTuning
    {
        public string id;
        public string use;              // swing / throw / place / hold / open
        public int[] damage = new int[0];
        public float[] value = new float[0];  // 振る時間・届く距離・長さ・角度・落ちる速さ（型による）
        public int[] uses = new int[0];       // 使える回数（-1 は回数でなく時間）
        public float lifeSeconds;
    }

    [Serializable]
    public class EnemyTuning
    {
        public string id;
        public int hp;
        public float speed;
        public float attackRange;
        public int damage;
        public int clayDrop;
        public float windupSeconds;
        public float recoverSeconds;
        public float noticeRange;
        public float giveUpRange;
    }
}

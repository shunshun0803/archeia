using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// ダッシュ攻撃（スプリント中の攻撃＝段 5）の候補クリップ（2026-11-15 試遊で B2 / B3 / B8 に絞られた）。
    /// 実際に再生するクリップは Animator の Attack5 ステート（メニュー Tinker/Animation/Dash Attack Variant/… が差し替える）で、
    /// この enum は「そのクリップに合う当たり区間・剣閃区間・つなぎ・終わりの点」を選ぶための印。
    ///
    /// 【なぜ分けるか】剣先の速さの山・前へ進む距離・戻りの長さがクリップごとに違うので、区間を共通にすると空振りや棒立ちが出る。
    /// 値はクリップを人型の主人公に当てて剣先の速さを 100 分割で実測したもの（B2=0.88 秒・B3=0.82 秒・B8=1.33 秒）。
    /// 当たり・剣閃は normalizedTime 区間で指定する（Animation Event を使わない＝素材のインポート設定に触らない）流儀のまま。
    /// </summary>
    public enum DashAttackVariant
    {
        /// <summary>ARPG Warrior の走り斬り。2.2m 踏み込み、振り 0.30〜0.46（既定）。</summary>
        B2 = 0,
        /// <summary>ARPG Warrior の「回避からコンボ 1」。踏み込みは 1.1m と短いが、振りの速さは最大（剣先 138m/s）。</summary>
        B3 = 1,
        /// <summary>Shinabro 剣盾 Skill6 Move。一度 1.2m 溜めて下がってから 4.7m 突っ込む大技。</summary>
        B8 = 2,
    }

    public static class DashAttackVariants
    {
        /// <summary>Animator の Attack5 に割り当てるクリップ名（Assets/_Dev/Animation/Player/DashAttack/ の .anim と同名）。</summary>
        public static string ClipName(DashAttackVariant v) => v.ToString();

        /// <summary>
        /// 候補に合わせてダッシュ攻撃の値だけ書き換えた設定を返す（他の段はそのまま）。
        /// 実測（正規化進捗）：
        ///  B2: 剣先の山 0.20〜0.24（48m/s・振りかぶり）→ 0.32〜0.44（31〜49m/s・本振り）、踏み込みは 0.35 でほぼ完了、0.48 以降は剣先が止まる。
        ///  B3: 0.28〜0.44（37→44→68m/s）が本振り、踏み込み 1.1m は 0.45 まで。0.76〜0.92 の 2 回目の振りは使わず切る。
        ///  B8: 0〜0.2 は後ろへ 1.25m 溜める、0.28〜0.44 で突っ込みながら斬る（54〜65m/s）、0.68〜0.92 の追撃は切る。
        /// </summary>
        public static PlayerAttackSettings Apply(PlayerAttackSettings s, DashAttackVariant v)
        {
            switch (v)
            {
                case DashAttackVariant.B3:
                    s.HitWindow5 = new Vector2(0.28f, 0.46f);
                    s.TrailWindow5 = new Vector2(0.26f, 0.48f);
                    s.ChainPointDash = 0.52f;   // 当たり区間が閉じた後
                    s.EndPointDash = 0.60f;     // 0.6 以降は戻り＋2 回目の振りの助走なので切る
                    break;
                case DashAttackVariant.B8:
                    s.HitWindow5 = new Vector2(0.26f, 0.46f);
                    s.TrailWindow5 = new Vector2(0.26f, 0.48f);
                    s.ChainPointDash = 0.52f;
                    s.EndPointDash = 0.62f;     // 0.44〜0.68 は剣先が止まっている（決めポーズ）。追撃の動きに入る前に返す
                    break;
                default: // B2
                    s.HitWindow5 = new Vector2(0.30f, 0.47f);
                    s.TrailWindow5 = new Vector2(0.28f, 0.50f);
                    s.ChainPointDash = 0.52f;
                    s.EndPointDash = 0.62f;     // 0.48 以降は剣先が止まる戻り（0.84〜0.94 で剣を納める動き）
                    break;
            }
            return s;
        }
    }
}

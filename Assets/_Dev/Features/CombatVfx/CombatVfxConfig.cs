using UnityEngine;
using UnityEngine.VFX;

namespace TinkerTinker.CombatVfx
{
    /// <summary>当たりに重ねる斬撃の火花の方式（CombatVfxConfig.HitStyle）。
    /// 2026-12-07 Cartoon FX を片付けた時に「Pack（Cartoon FX）」を外した。</summary>
    public enum PackHitStyle { InHouse, HovlMark }

    /// <summary>
    /// VFX Graph 系エフェクトの「設定と参照の窓口」。
    /// シーン上の GameObject にアタッチし、VContainer の RegisterComponentInHierarchy で
    /// <see cref="CombatVfxDirector"/> へ注入する（CombatFxConfig / PlayerView と同じ配線パターン）。
    ///
    /// 【役割】
    /// ・ユーザーがオーサリングした .vfx を載せた <see cref="VisualEffect"/> コンポーネントへの参照を保持する。
    /// ・VFX の発生位置を決める基準となる <see cref="SpawnAnchor"/>（キャラ追従の空 Transform）を保持する。
    /// ・Inspector 調整値 <see cref="CombatVfxSettings"/> を保持する。
    ///
    /// 【なぜ Model から位置を取らないのか】
    /// PlayerModel は純粋 C# で Transform/座標を公開していない（描画都合をモデルに持ち込まない方針）。
    /// そこで「シーン上のアンカー」をこの MonoBehaviour に持たせ、Director はそこから world 座標/向きを得る。
    /// アンカーはプレイヤーの子（胸や剣の根元あたり）に置くと、移動・回頭に自動で追従する。
    /// </summary>
    public sealed class CombatVfxConfig : MonoBehaviour
    {
        [SerializeField] CombatVfxSettings _settings = CombatVfxSettings.Default;

        [Header("VFX 参照（ユーザーが .vfx を載せた VisualEffect を割り当てる）")]
        [Tooltip("スラッシュ軌跡用の VisualEffect。Step 2 で使用")]
        [SerializeField] VisualEffect _slashTrail;

        [Tooltip("ヒットスパーク用の VisualEffect。Step 1 の配管確認＆Step 3 で使用")]
        [SerializeField] VisualEffect _hitSpark;

        [Header("剣閃（刃を追跡するウェポントレイル）")]
        [Tooltip("剣の刃を追って軌跡を張る WeaponTrail。攻撃中だけ Director が emit を ON にする")]
        [SerializeField] WeaponTrail _weaponTrail;

        [Header("回避の残像")]
        [Tooltip("回避（ダッシュ/ブリンク）の瞬間に残像を置いていく AfterimageEmitter。回避開始で Director が Play する")]
        [SerializeField] AfterimageEmitter _afterimage;

        [Header("剣閃の追加レイヤーと火の粉")]
        [Tooltip("芯の剣閃（_weaponTrail）と一緒に ON/OFF する追加の剣閃。外側の太く長く残る光の層（グロー）など")]
        [SerializeField] WeaponTrail[] _extraWeaponTrails;

        [Tooltip("本振りの間、剣先から火の粉を散らす BladeSparkEmitter")]
        [SerializeField] BladeSparkEmitter _bladeSparks;

        [Header("ヒットの閃光")]
        [Tooltip("攻撃が当たった点に斬撃の筋・光芒・輪を出す HitFlashEmitter（VFX Graph のヒットスパークに重ねる）")]
        [SerializeField] HitFlashEmitter _hitFlash;

        [Header("走りの砂煙")]
        [Tooltip("走っている時、足の着地に合わせて砂煙を出す FootstepDust。Director が移動速度を渡す")]
        [SerializeField] FootstepDust _footstepDust;

        [Tooltip("スキルの見た目（衝撃波・飛ぶ斬撃・光の柱・足元の紋様）")]
        [SerializeField] SkillFxEmitter _skillFx;

        [Tooltip("ヒットの火花の噴出")]
        [SerializeField] HitBurstEmitter _hitBurst;

        [Header("素材パックのエフェクト（JMO CFXR / Hovl Sword slash）")]
        [Tooltip("素材パックのプレハブを使い回すプール。Tinker/VFX/Wire Pack Effects で全シーンに配線する。未設定なら何も出ない")]
        [SerializeField] PrefabFxPool _packFx;

        [Header("当たり・衝撃波の見た目（2026-12-06 Cartoon FX を減らす。案は Tools/Studio の hitfx_pick）")]
        // 2026-12-06 ユーザー採用：当たり＝H2（自前＋Hovl の刃の筋）、衝撃波＝W1（自前）。Cartoon FX は 2026-12-07 に全部片付けた。
        // 刃の筋の素材・色・大きさは Resources/SkillFxSequences/HitMark.asset（番号 102）で調整する＝シーンの配線なしで全章に効く。
        [Tooltip("通常の当たりに重ねる斬撃の火花：InHouse＝自前の層だけ、HovlMark＝自前＋Hovl の刃の筋（採用）")]
        [SerializeField] PackHitStyle _packHitStyle = PackHitStyle.HovlMark;
        // スキルの地面の衝撃波は自前（地を這う輪＋空気のゆがみ＋土煙）だけ。Cartoon FX の青い波との切り替えは 2026-12-07 に外した。

        [Header("地面の跡（ひび割れ・焦げ・砂煙・破片）")]
        [Tooltip("ダイブ着地・スキルの衝撃波・重い一撃・ボスの着地/叩きつけ・ラストライツで地面に跡を残す。Tinker/VFX/Wire Ground Marks で配線")]
        [SerializeField] GroundMarkEmitter _groundMarks;

        [Header("層になった衝撃演出（AAA 第 2 弾）")]
        [Tooltip("空気のゆがみの輪・煙・熾火・火花。主人公の一撃とボスの着地・着弾の層を重ねる。Tinker/VFX/Wire AAA Effects で配線")]
        [SerializeField] ImpactLayersEmitter _impactLayers;

        [Header("SlashTrail(三日月)の配置方法")]
        [Tooltip("ON: Director は Transform を動かさず OnPlay だけ送る。Slash Effect をキャラの子にして " +
                 "シーンで手で置く（位置/向きを直感的に調整できる）。\n" +
                 "OFF: Director が SpawnAnchor＋前方/高さオフセットへ自動配置し forward を向ける（従来方式）")]
        [SerializeField] bool _slashTrailManualPlacement = true;

        [Header("発生基準")]
        [Tooltip("VFX の発生位置/向きの基準となる Transform。プレイヤーの子に置くと追従する。未設定ならこの GameObject の transform を使う")]
        [SerializeField] Transform _spawnAnchor;

        /// <summary>Inspector で調整したチューニング値。Director が参照する。</summary>
        public CombatVfxSettings Settings => _settings;

        void Awake()
        {
            // 剣の当たり判定の延長を 0.9→0.45 に絞った（PlayerView.BladeReachTuned）ので、剣閃（芯・グロー・陽炎）も同じだけ縮める。
            // Awake はシーンの保存値から Play のたびに 1 回だけ走る＝累積して縮み続けることはない。
            if (_weaponTrail != null) _weaponTrail.ReduceTipExtension(TinkerTinker.PlayerController.PlayerView.BladeReachReduction);
            if (_extraWeaponTrails != null)
                foreach (var t in _extraWeaponTrails) if (t != null) t.ReduceTipExtension(TinkerTinker.PlayerController.PlayerView.BladeReachReduction);
        }

        /// <summary>スラッシュ軌跡用 VisualEffect（未割り当てなら null）。</summary>
        public VisualEffect SlashTrail => _slashTrail;

        /// <summary>ヒットスパーク用 VisualEffect（未割り当てなら null）。</summary>
        public VisualEffect HitSpark => _hitSpark;

        /// <summary>剣閃のウェポントレイル（未割り当てなら null）。</summary>
        public WeaponTrail WeaponTrail => _weaponTrail;

        /// <summary>回避の残像（未割り当てなら null）。</summary>
        public AfterimageEmitter Afterimage => _afterimage;

        /// <summary>
        /// 剣閃・火の粉をまとめて ON/OFF する（本振り区間だけ ON）。芯の剣閃・追加レイヤー・火の粉のどれが未設定でも動く。
        /// </summary>
        public void SetSwingEffects(bool emit)
        {
            if (_weaponTrail != null) _weaponTrail.SetEmit(emit);
            if (_extraWeaponTrails != null)
            {
                foreach (var t in _extraWeaponTrails) if (t != null) t.SetEmit(emit);
            }
            if (_bladeSparks != null) _bladeSparks.SetEmit(emit);
        }

        /// <summary>
        /// 特殊ゲージで剣閃を明るく・色づける（SpecialBladeGlow が呼ぶ）。芯と外側の光の層だけ。
        /// 陽炎の層（名前に Heat を含む）は色でなく空気のゆがみを描くので触らない。
        /// </summary>
        public void SetTrailBoost(float brightness, Color tint, float tintAmount)
        {
            if (_weaponTrail != null) _weaponTrail.SetBoost(brightness, tint, tintAmount);
            if (_extraWeaponTrails == null) return;
            foreach (var t in _extraWeaponTrails)
                if (t != null && !t.name.Contains("Heat")) t.SetBoost(brightness, tint, tintAmount);
        }

        public Color BuildTintColor { get; private set; } = Color.white;
        public float BuildTintAmount { get; private set; }

        /// <summary>
        /// ビルドの共鳴の色を、主人公の剣閃（芯・外側の光）・打撃の閃光・火花・回避の残像・Hovl 斬撃パックへ一括で書く（BuildVisuals が呼ぶ）。
        /// amount 0 で元の色へ戻る。陽炎の層（名前に Heat を含む）は色でなく空気のゆがみなので触らない。
        /// </summary>
        public void SetBuildTint(Color tint, float amount)
        {
            BuildTintColor = tint;
            BuildTintAmount = Mathf.Clamp01(amount);
            if (_weaponTrail != null) _weaponTrail.SetPalette(tint, amount);
            if (_extraWeaponTrails != null)
                foreach (var t in _extraWeaponTrails)
                    if (t != null && !t.name.Contains("Heat")) t.SetPalette(tint, amount);
            _hitFlash?.SetBuildTint(tint, amount);
            _hitBurst?.SetBuildTint(tint, amount);
            Afterimage?.SetBuildTint(tint, amount);
        }

        /// <summary>ヒットの閃光（未割り当てなら null）。</summary>
        public HitFlashEmitter HitFlash => _hitFlash;

        /// <summary>走りの砂煙（未割り当てなら null）。</summary>
        public FootstepDust FootstepDust => _footstepDust;

        public SkillFxEmitter SkillFx => _skillFx;

        public HitBurstEmitter HitBurst => _hitBurst;

        /// <summary>素材パックのエフェクトのプール（未配線なら null）。</summary>
        public PrefabFxPool PackFx => _packFx;

        /// <summary>当たりに重ねる斬撃の火花の方式（撮り比べのため実行中も切り替えられる）。</summary>
        public PackHitStyle HitStyle { get => _packHitStyle; set => _packHitStyle = value; }

        /// <summary>層になった衝撃演出（未配線なら null）。</summary>
        public ImpactLayersEmitter ImpactLayers => _impactLayers;

        /// <summary>地面のひび割れ・焦げ跡（未配線なら null）。</summary>
        public GroundMarkEmitter GroundMarks => _groundMarks;

        /// <summary>
        /// SlashTrail を手動配置するか。true なら Director は Transform を動かさず OnPlay だけ送る
        /// （Slash Effect をキャラの子にして手で置く前提）。false なら従来のオフセット自動配置。
        /// </summary>
        public bool SlashTrailManualPlacement => _slashTrailManualPlacement;

        /// <summary>発生基準の Transform。未設定時はこの GameObject 自身を返す（null 安全）。</summary>
        public Transform SpawnAnchor => _spawnAnchor != null ? _spawnAnchor : transform;
    }
}

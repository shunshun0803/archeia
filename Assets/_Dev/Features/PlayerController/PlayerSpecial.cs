namespace TinkerTinker.PlayerController
{
    /// <summary>△ で出す技の種類（特殊攻撃／強化特殊攻撃）。</summary>
    public enum SpecialKind
    {
        Special, // 押す（タップ）：何も払わない短い技
        Ex,      // 長押し：特殊ゲージを 1 本払う大技。出している間は無敵
    }

    /// <summary>特殊攻撃の中身の作り方。</summary>
    public enum SpecialMoveKind
    {
        /// <summary>地上の「強攻撃 1 段目」の経路（攻撃 FSM の段 1＋HeavyCombo。刃の当たり区間で当てる）。初期の特殊攻撃＝ヘビースラッシュ。</summary>
        HeavyStrike,
        /// <summary>スキル FSM の番号（PlayerSkillMoveset の一撃・SkillFxSequence・Animator の ChargeN ステートをそのまま使う）。</summary>
        SkillSlot,
    }

    /// <summary>
    /// 特殊攻撃 1 つ分のデータ。
    /// 【なぜデータか】ビルド（強化カード）で特殊攻撃を丸ごと入れ替えるため。新しい技は「Animator のステート」「一撃の表」
    /// 「終わりの進捗」「演出の台本」「技名」を、既存のスキル番号の枠（SkillSlot）に用意して、ここへ番号を書くだけで増やせる。
    /// </summary>
    public readonly struct SpecialMove
    {
        public readonly string Id;
        /// <summary>技名（MoveNames が表示に使う）。</summary>
        public readonly string Name;
        public readonly SpecialMoveKind Kind;
        /// <summary>SkillSlot の時のスキル番号（PlayerModel.ChargeIndexBase+n など）。HeavyStrike では 0。</summary>
        public readonly int SkillIndex;

        public SpecialMove(string id, string name, SpecialMoveKind kind, int skillIndex)
        {
            Id = id; Name = name; Kind = kind; SkillIndex = skillIndex;
        }
    }

    /// <summary>特殊攻撃の組（△ と △ 長押し）。</summary>
    public sealed class SpecialSet
    {
        public readonly string Id;
        public readonly SpecialMove Special;
        public readonly SpecialMove Ex;
        /// <summary>モーション・一撃の表・演出の台本まで作り終えたか。false の組は強化カードの抽選に出ない（PerkCatalog が見る）。</summary>
        public readonly bool Implemented;

        public SpecialSet(string id, SpecialMove special, SpecialMove ex, bool implemented = true)
        {
            Id = id; Special = special; Ex = ex; Implemented = implemented;
        }

        /// <summary>このスキル番号が、この組の特殊攻撃・強化特殊攻撃のどちらかか。</summary>
        public bool OwnsSkill(int skillIndex) =>
            skillIndex != 0 && ((Special.Kind == SpecialMoveKind.SkillSlot && Special.SkillIndex == skillIndex)
                                || (Ex.Kind == SpecialMoveKind.SkillSlot && Ex.SkillIndex == skillIndex));
    }

    /// <summary>
    /// 特殊攻撃の組の一覧（Docs/Perks.md §3）。強化カード「特殊攻撃：◯◯」を選ぶと PlayerModel.SpecialSet がこの中のどれかになる。
    ///
    /// 【番号の枠】技はスキル FSM の「派生攻撃の枠」（番号 11〜15。Animator の Charge1〜5・技データの Charge1〜5）に置く：
    /// C1＝スカイフォール（天空の強化特殊攻撃）、C2＝ライジングエッジ（天空の特殊攻撃）、C3〜C5＝今は WarriorMoveset の剣盾スキル（初期の組が C5 を使う）。
    /// 【組の状態】組の定義が揃っていれば Implemented=true。戦闘への接続前はカード側で抽選を保留できる。
    /// </summary>
    public static class SpecialSets
    {
        public const string HeavySlashName = "ヘビースラッシュ";
        public const string LandCrushName = "ランドクラッシュ";
        public const string RisingEdgeName = "ライジングエッジ";
        public const string SkyFallName = "スカイフォール";

        /// <summary>天空の強化特殊攻撃のスキル番号（Charge1 の枠）。</summary>
        public const int SkyFallSkillIndex = PlayerModel.ChargeIndexBase + 1;
        /// <summary>天空の特殊攻撃のスキル番号（Charge2 の枠）。</summary>
        public const int RisingEdgeSkillIndex = PlayerModel.ChargeIndexBase + 2;

        public const string ShadowThrustName = "シャドウスラスト";
        public const string MirageName = "ミラージュ";
        /// <summary>残光の特殊攻撃シャドウスラストのスキル番号（Charge6 の枠）。</summary>
        public const int ShadowThrustSkillIndex = PlayerModel.ChargeIndexBase + 6;
        /// <summary>残光の強化特殊攻撃ミラージュのスキル番号（Charge7 の枠）。</summary>
        public const int MirageSkillIndex = PlayerModel.ChargeIndexBase + 7;

        public const string FrostEdgeName = "フロストエッジ";
        public const string FrostBloomName = "フロストブルーム";
        /// <summary>氷の特殊攻撃フロストエッジのスキル番号（Charge8 の枠。クリップは C3 スピンエッジと同じ）。</summary>
        public const int FrostEdgeSkillIndex = PlayerModel.ChargeIndexBase + 8;
        /// <summary>氷の強化特殊攻撃フロストブルームのスキル番号（Charge9 の枠。クリップは C4 ワールウィンドと同じ）。</summary>
        public const int FrostBloomSkillIndex = PlayerModel.ChargeIndexBase + 9;

        public const string WispShotName = "ウィスプショット";
        public const string WispLegionName = "ウィスプレギオン";
        /// <summary>灯の精の特殊攻撃ウィスプショットのスキル番号（Charge10 の枠。クリップは Sword2 Attack09＝剣を掲げて振り下ろす）。</summary>
        public const int WispShotSkillIndex = PlayerModel.ChargeIndexBase + 10;
        /// <summary>灯の精の強化特殊攻撃ウィスプレギオンのスキル番号（Charge11 の枠。クリップは剣盾 Combo06_All＝3 連の剣）。</summary>
        public const int WispLegionSkillIndex = PlayerModel.ChargeIndexBase + 11;

        public const string BloodRushName = "ブラッドラッシュ";
        public const string LastFuryName = "ラストフューリー";
        /// <summary>狂戦士の特殊攻撃ブラッドラッシュのスキル番号（Charge12 の枠。クリップは ARPG Samurai の Attack_Heavy2＝踏み込んで約 1.5 回転）。</summary>
        public const int BloodRushSkillIndex = PlayerModel.ChargeIndexBase + 12;
        /// <summary>狂戦士の強化特殊攻撃ラストフューリーのスキル番号（Charge13 の枠。クリップは Frank 刀 S1_Skill02＝跳んで回転斬り）。</summary>
        public const int LastFurySkillIndex = PlayerModel.ChargeIndexBase + 13;

        public const string ThunderThrustName = "サンダースラスト";
        public const string ThunderCircleName = "サンダーサークル";
        /// <summary>雷の特殊攻撃サンダースラスト（雷突き）のスキル番号（Charge14 の枠。クリップは Sword2 Skill05＝構えて踏み込む突き）。</summary>
        public const int ThunderThrustSkillIndex = PlayerModel.ChargeIndexBase + 14;
        /// <summary>雷の強化特殊攻撃サンダーサークル（雷鳴の円）のスキル番号（Charge15 の枠。クリップは Sword2 Attack11＝剣を掲げて振り下ろす）。</summary>
        public const int ThunderCircleSkillIndex = PlayerModel.ChargeIndexBase + 15;

        public const string FireSlashName = "紅蓮三連波";
        public const string FirePillarName = "業火連爆";
        /// <summary>炎の特殊攻撃 ブレイズスラッシュのスキル番号（Charge16 の枠。クリップは Frank 剣盾 Attack06＝頭上から斬り下ろす。地面に炎の線を残す）。</summary>
        public const int FireSlashSkillIndex = PlayerModel.ChargeIndexBase + 16;
        /// <summary>炎の強化特殊攻撃 火柱のスキル番号（Charge17 の枠。クリップは Frank 剣盾 Skill05＝地面すれすれを突いて斬り上げる）。</summary>
        public const int FirePillarSkillIndex = PlayerModel.ChargeIndexBase + 17;

        public const string PurifyId = "purify";
        public const string SteelId = "steel";
        public const string ShieldChargeName = "金剛地割れ";
        public const string SteadfastName = "金剛領域";
        public const int ShieldChargeSkillIndex = PlayerModel.ChargeIndexBase + 18;
        public const int SteadfastSkillIndex = PlayerModel.ChargeIndexBase + 19;

        /// <summary>祓いの初期の組：ヘビースラッシュ（今の強攻撃 1 段目）／ランドクラッシュ（跳んで叩きつけ・大きな衝撃波。旧 Charge5＝Frank Warrior Skill03）。</summary>
        public static readonly SpecialSet Default = new SpecialSet(
            PurifyId,
            new SpecialMove("heavy_slash", HeavySlashName, SpecialMoveKind.HeavyStrike, 0),
            new SpecialMove("land_crush", LandCrushName, SpecialMoveKind.SkillSlot, PlayerModel.ChargeIndexBase + 5));

        /// <summary>天空：ライジングエッジ（打ち上げて自分も跳ぶ。□ で空中攻撃へつなぐ）／スカイフォール（Sword2 Combo08_All：打ち上げ → 空中連撃 → 叩き落とし）。</summary>
        public static readonly SpecialSet Sky = new SpecialSet(
            "sky",
            new SpecialMove("rising_edge", RisingEdgeName, SpecialMoveKind.SkillSlot, RisingEdgeSkillIndex),
            new SpecialMove("sky_fall", SkyFallName, SpecialMoveKind.SkillSlot, SkyFallSkillIndex));

        /// <summary>残光：シャドウスラスト（ダッシュ攻撃のクリップで約 7m 駆け抜け、通り道の相手を斬る）／ミラージュ（刀 S3_Skill01、分身 2 体が遅れて同じ動きをなぞる）。</summary>
        public static readonly SpecialSet Afterglow = new SpecialSet(
            "afterglow",
            new SpecialMove("shadow_thrust", ShadowThrustName, SpecialMoveKind.SkillSlot, ShadowThrustSkillIndex),
            new SpecialMove("mirage", MirageName, SpecialMoveKind.SkillSlot, MirageSkillIndex));
        /// <summary>氷：フロストエッジ（スピンエッジのモーション。当たりに冷え 50）／フロストブルーム（ワールウィンドのモーション。当たった全員に冷え 100＝即凍結、最後の一撃で凍った敵を砕く）。</summary>
        public static readonly SpecialSet Frost = new SpecialSet(
            "frost",
            new SpecialMove("frost_edge", FrostEdgeName, SpecialMoveKind.SkillSlot, FrostEdgeSkillIndex),
            new SpecialMove("frost_bloom", FrostBloomName, SpecialMoveKind.SkillSlot, FrostBloomSkillIndex));
        /// <summary>灯の精：ウィスプショット（剣を掲げて振り下ろし、精が全員 扇に前へ飛ぶ）／ウィスプレギオン（3 連の剣に合わせて精が倍になり全員が突撃。無敵）。</summary>
        public static readonly SpecialSet Wisp = new SpecialSet(
            "wisp",
            new SpecialMove("wisp_shot", WispShotName, SpecialMoveKind.SkillSlot, WispShotSkillIndex),
            new SpecialMove("wisp_legion", WispLegionName, SpecialMoveKind.SkillSlot, WispLegionSkillIndex));
        /// <summary>狂戦士：ブラッドラッシュ（踏み込んで回転。最大 HP の 5% を払い・威力 2 倍。HP は 1 未満にならない）／ラストフューリー（跳んで回転斬り。当たった敵 1 体ごとに最大 HP の 3% 回復・1 回 30% まで。無敵）。</summary>
        public static readonly SpecialSet Berserk = new SpecialSet(
            "berserk",
            new SpecialMove("blood_rush", BloodRushName, SpecialMoveKind.SkillSlot, BloodRushSkillIndex),
            new SpecialMove("last_fury", LastFuryName, SpecialMoveKind.SkillSlot, LastFurySkillIndex));

        /// <summary>雷：サンダースラスト（雷突き。踏み込んで 2 連の突き、当たった敵に大きな帯電）／サンダーサークル（雷鳴の円。剣を掲げ、周り 6m に落雷の雨を約 1.2 秒降らせる。無敵）。</summary>
        public static readonly SpecialSet Thunder = new SpecialSet(
            "thunder",
            new SpecialMove("thunder_thrust", ThunderThrustName, SpecialMoveKind.SkillSlot, ThunderThrustSkillIndex),
            new SpecialMove("thunder_circle", ThunderCircleName, SpecialMoveKind.SkillSlot, ThunderCircleSkillIndex));

        /// <summary>炎：ブレイズスラッシュ（頭上から斬り下ろし、前の地面に 6m・3 秒の炎の線）／火柱（足元から大きな火柱が立ち周り 4m を燃やす。無敵）。</summary>
        public static readonly SpecialSet Fire = new SpecialSet(
            "fire",
            new SpecialMove("fire_slash", FireSlashName, SpecialMoveKind.SkillSlot, FireSlashSkillIndex),
            new SpecialMove("fire_pillar", FirePillarName, SpecialMoveKind.SkillSlot, FirePillarSkillIndex));

        /// <summary>鋼の技の組。アニメーションと効果の呼び出しは戦闘への接続時に追加する。</summary>
        public static readonly SpecialSet Steel = new SpecialSet(
            SteelId,
            new SpecialMove("shield_charge", ShieldChargeName, SpecialMoveKind.SkillSlot, ShieldChargeSkillIndex),
            new SpecialMove("steadfast", SteadfastName, SpecialMoveKind.SkillSlot, SteadfastSkillIndex));

        public static readonly SpecialSet[] All = { Default, Sky, Afterglow, Frost, Wisp, Berserk, Thunder, Fire, Steel };

        /// <summary>番号から組を引く（無ければ null）。</summary>
        public static SpecialSet Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id == "default") return Default; // 旧番号でも初期の組を引けるようにする。
            foreach (var s in All) if (s.Id == id) return s;
            return null;
        }

        /// <summary>この番号の組が実装済みか（未知の番号は false）。</summary>
        public static bool IsImplemented(string id) => Find(id)?.Implemented ?? false;
    }

    /// <summary>
    /// △ の押す／長押しを判別する小さな状態機械（純粋 C#・テスト可能）。
    ///
    /// 【なぜ離した時に出すか】押した瞬間には、タップか長押しかまだ分からない。
    /// ・0.25 秒より前に離した → 離した瞬間に特殊攻撃（タップ。最大 0.25 秒の遅れだが、離すのは普通 0.1 秒前後なので体感は軽い）
    /// ・0.25 秒押し続けた → その瞬間に強化特殊攻撃（ゲージが 1 本以上ある時）。無ければ普通の特殊攻撃
    /// ・空中では急降下（ダイブスラッシュ）を即出したいので、押した瞬間に出す（instant）
    /// 一度出したら、そのボタンを離すまで二重に出さない。
    /// </summary>
    public sealed class SpecialInput
    {
        public const float HoldSeconds = 0.25f;

        public enum Fire { None, Special, Ex }

        bool _down;
        bool _fired;
        float _held;

        public bool IsDown => _down;

        /// <summary>毎フレーム呼ぶ。戻り値はこのフレームに出す技。</summary>
        /// <param name="pressedThisFrame">このフレームに押したか。</param>
        /// <param name="held">押し続けているか。</param>
        /// <param name="canEx">ゲージが 1 本以上あり、強化特殊攻撃を出してよいか。</param>
        /// <param name="instant">押した瞬間に特殊攻撃を出す（空中）。</param>
        public Fire Update(bool pressedThisFrame, bool held, float deltaTime, bool canEx, bool instant = false)
        {
            if (pressedThisFrame)
            {
                _down = true;
                _fired = false;
                _held = 0f;
                if (instant) { _fired = true; return Fire.Special; }
            }
            if (!_down) return Fire.None;
            if (held)
            {
                _held += deltaTime;
                if (!_fired && _held >= HoldSeconds)
                {
                    _fired = true;
                    return canEx ? Fire.Ex : Fire.Special; // ゲージが無ければ普通の特殊攻撃
                }
                return Fire.None;
            }
            // 離した。まだ何も出していなければタップ＝特殊攻撃。
            _down = false;
            return _fired ? Fire.None : Fire.Special;
        }

        /// <summary>押下の追跡をやめる（L2 を押した・戦えない状態になった時）。</summary>
        public void Cancel() { _down = false; _fired = true; _held = 0f; }
    }
}

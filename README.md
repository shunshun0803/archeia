# ARCHEIA ─ The Ember Rite ─

大勢の敵を斬り払う集団戦と、相手の動きを読んで戦う 1 対 1 のボス戦を組み合わせた、三人称の 3D アクションゲームです。全 6 章を最後まで遊べます。個人で制作しました。

**[紹介動画（2 分 23 秒）](https://youtu.be/ANa9Hl2qNRw)** ／ **[Windows 版のダウンロード（ZIP・約 970 MB）](https://drive.google.com/file/d/1yynbcyGi0190MyJAkHoSGTclK9T64G3J/view)** ／ [ポートフォリオ](https://shunshun0803.github.io/portfolio-site/)

![第 1 章：機械兵の群れを斬り払う](Docs/Screenshots/horde.webp)

| | |
|---|---|
| エンジン | Unity 6（6000.3.16f1）／ Universal Render Pipeline 17.3 |
| 言語 | C# ／ HLSL |
| 主なライブラリ | VContainer（DI）・R3（Reactive）・UniTask・Cinemachine |
| 対応 | Windows 64bit（ゲームパッド推奨、キーボードとマウスも可） |

## このリポジトリについて

- **読むためのソースコードです。** モデル・モーション・音・エフェクトなどの外部素材は再配布できないため、素材の本体、シーン、`.meta` は入れていません。Unity で開いてもゲームは動きません。動作は上の動画か Windows 版でご確認ください。
- 開発は非公開のリポジトリで行い、公開できるファイルだけをここへ移しました。そのため、過去のコミットは含まれていません。
- コードのコメントに出てくる `Docs/...` や `CLAUDE.md` は開発中の資料で、ここには入れていません。

## 開発の進め方（AI との分担）

コードの多くは AI（Claude Code）に書かせています。そのうえで、次のことは自分で決め、自分の手で確かめました。

- **何を作るか**：ゲームの方向、世界観、章の構成、各章の目玉。
- **設計の決まり**：MVP と DI による役割分担、ルールを純粋な C# に置いてテストを書くこと、コメントに理由を残すこと。これを指示書にまとめ、AI に従わせました。
- **素材の選定と導入**：キャラクター、ボス、モーション、音。
- **遊んで直す**：機能ができるたびに遊び、問題を見つけて直す方向を決めました。動きや敵の強さの数値も、遊びながら調整しました。

主人公の Animator の基本部分、Cinemachine カメラの組み立てと調整、共通部品 `com.shun0.foundations` は自分で作りました。

## 設計

機能ごとにフォルダーを分け、次の役割で作っています。

| 層 | 役割 |
|---|---|
| Model | ルールと状態。純粋な C# で書き、単体テストで確かめる |
| View | 表示と入力。状態を受け取って描き、入力を `Observable` で出す |
| Presenter | Model と View をつなぐ。購読をまとめて破棄する |
| Scope | VContainer で依存を組み立てる |

- **ルールを MonoBehaviour から切り離す**：コンボ、回避の無敵、パリィ、ボスの思考などを純粋な C# に置き、Unity の EditMode テスト（1,000 件超）で確かめています。
- **ボスの AI を「体」と「頭脳」に分ける**：アニメ・当たり区間・隙は状態遷移（体）が持ち、いつ何を出すかはビヘイビアツリーと技の点数づけ（頭脳）が決めます。
- **群れを 1 つの Presenter で動かす**：雑魚ごとに DI のスコープを作らず、配列の Model とプールした View をまとめて更新します。囲む輪と「攻撃の番」で、同時に斬りかかる数を抑えています。
- **機能どうしを直接つながない**：戦闘の出来事はイベントハブに流し、画面演出・音・HUD がそれぞれ購読します。

## 最初に読んでほしいファイル

| 見どころ | ファイル |
|---|---|
| 刃の通り道に当たる判定 | [CapsuleSweeper.cs](Assets/_Dev/Features/Combat/CapsuleSweeper.cs)（前フレームから今の位置まで補間）、[HitRegistry.cs](Assets/_Dev/Features/Combat/HitRegistry.cs)（一振りで同じ相手に 1 回だけ当てる） |
| 群れの制御 | [HordeDirector.cs](Assets/_Dev/Features/Grunt/HordeDirector.cs)、[GruntHordePresenter.cs](Assets/_Dev/Features/Grunt/GruntHordePresenter.cs) |
| ボスの AI | [BossModel.cs](Assets/_Dev/Features/Boss/BossModel.cs)（体）、[BossBrain.cs](Assets/_Dev/Features/Boss/Brain/BossBrain.cs)・[BehaviorTree.cs](Assets/_Dev/Features/Boss/Brain/BehaviorTree.cs)（頭脳） |
| 時間で燃え減る体力「命火」 | [LifeFlameModel.cs](Assets/_Dev/Features/LifeFlame/LifeFlameModel.cs)、[LifeFlameRules.cs](Assets/_Dev/Features/LifeFlame/LifeFlameRules.cs)（数値とその理由） |
| 祝福によるビルド | [PerkModel.cs](Assets/_Dev/Features/Perks/PerkModel.cs)（抽選と段階）、[PerkCatalog.cs](Assets/_Dev/Features/Perks/PerkCatalog.cs)（祝福の定義） |
| 当たった者だけを止める演出 | [AnimatorFreeze.cs](Assets/_Dev/Features/Combat/AnimatorFreeze.cs) |
| RenderGraph のポストエフェクト | [CombatScreenFxRendererFeature.cs](Assets/_Dev/Features/CombatFx/CombatScreenFxRendererFeature.cs)、[CombatScreenFx.shader](Assets/_Dev/ShaderLab/HLSL/CombatScreenFx.shader) |
| 剣閃（刃が通った面をメッシュにする） | [WeaponTrail.cs](Assets/_Dev/Features/CombatVfx/WeaponTrail.cs) |
| GPU インスタンシングの草 | [GrassField.cs](Assets/_Dev/Features/Field/GrassField.cs)、[ToonGrass.shader](Assets/_Dev/ShaderLab/HLSL/ToonGrass.shader) |
| 自作の共通部品 | [com.shun0.foundations](Assets/_Packages/com.shun0.foundations/Runtime) |

## ぶつかった問題と解決方法

| 問題 | 原因 | 解決 |
|---|---|---|
| 攻撃モーションで主人公が床に埋まる | アニメのルートモーションと自前の移動が両方動かしていた | ルートモーションからは移動量だけを受け取り、重力と合わせて 1 回で動かす |
| 剣閃の先端がねじれる | カメラの向きで帯の幅方向を決めていた | 刃が通った面そのものをメッシュにする方式へ変えた |
| 雑魚の近接攻撃が一度も当たらない | モーションはその場で振るのに、離れた距離から振り始めていた | 振りかぶりの間に踏み込む（実測で剣先が 1.3m 足りなかった） |
| 刃を伸ばしたらボスが一瞬で倒れた | 「同じ一振りは 1 回だけ」の記録が、剣と蹴りで交互に消えていた | 直近の一振りを複数覚える |
| ボスの HP バーが出ない | 子スコープのボスが、親とは別の Model を受け取っていた | 親子で共有する物は親で Singleton にする |

## 画面

| 祝福を選ぶ | 業火ビルド |
|---|---|
| ![祝福のカードを選ぶ画面](Docs/Screenshots/blessing.webp) | ![炎で群れを燃やす](Docs/Screenshots/fire.webp) |
| **覚醒** | **第 1 章のボス ウラノス** |
| ![光の剣を飛ばす](Docs/Screenshots/awaken.webp) | ![竜型の機械のボス](Docs/Screenshots/dragon.webp) |
| **第 2 章のボス カルキノス** | **第 3 章のボス バトラクス** |
| ![カニ型の機械のボス](Docs/Screenshots/crab.webp) | ![カエル型の機械のボス](Docs/Screenshots/frog.webp) |
| **第 4 章のボス ナーガラジャ** | **第 5 章のボス テュポーン** |
| ![蛇型の機械のボス](Docs/Screenshots/snake.webp) | ![サメ型の機械のボス](Docs/Screenshots/shark.webp) |

## フォルダー構成

```
Assets/_Dev/
├── Features/         機能ごとのフォルダー（Model / View / Presenter / Scope と、Editor の組み立てツール）
│   ├── PlayerController, WeaponPresence, WingShield …  主人公
│   ├── Combat, CombatFx, CombatVfx, CombatHud …        判定・画面演出・エフェクト・HUD
│   ├── Boss, Grunt, LockOn …                           ボス・群れ・ロックオン
│   ├── LifeFlame, Perks …                              命火・祝福
│   ├── Field, Tide, Temple, Fortress, Volcano …        地形と、章ごとの仕掛け
│   └── Story, Travel, GameFlow, Menu, Audio …          物語・進行・メニュー・音
├── ShaderLab/        自作シェーダー
├── Tests/Editor/     EditMode の単体テスト
└── Tools/Editor/     計測の道具
Assets/_Packages/com.shun0.foundations/   自作の共通部品
```

## 外部素材と権利

ゲーム本体では、Unity Asset Store、Mixamo、BOOTH などの外部素材を使っています（音声：ししゃも（VOICELIB）、音楽：Wingless Seraph など）。素材ファイルはこのリポジトリに含まれていません。画面写真に写っている素材の権利は、それぞれの権利者にあります。

ソースコードは閲覧用に公開しています。ライセンスは付けていないため、転載・再利用・再配布はご遠慮ください。

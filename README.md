# ARCHEIA ─ The Ember Rite ─

大勢の敵を斬り払う集団戦と、相手の動きを読んで戦う 1 対 1 のボス戦を組み合わせた、三人称の 3D アクションゲームです。全 6 章を最後まで遊べます。個人で制作しました。

**[紹介動画（2 分 23 秒）](https://youtu.be/ANa9Hl2qNRw)** ／ [ポートフォリオ](https://shunshun0803.github.io/portfolio-site/)

![第 1 章：機械兵の群れを斬り払う](Docs/Screenshots/horde.webp)

| | |
|---|---|
| エンジン | Unity 6（6000.3.16f1）／ Universal Render Pipeline 17.3 |
| 言語 | C# ／ HLSL |
| 主なライブラリ | VContainer（DI）・R3（Reactive）・UniTask・Cinemachine |
| 対応 | Windows 64bit（ゲームパッド推奨、キーボードとマウスも可） |

## このリポジトリについて

- **読むためのソースコードです。** モデル・モーション・音・エフェクトなどの外部素材は再配布できないため、素材の本体、シーン、`.meta` は入れていません。Unity で開いてもゲームは動きません。動作は上の動画でご確認ください。
- 開発は非公開のリポジトリで行い、公開できるファイルだけをここへ移しました。そのため、過去のコミットは含まれていません。
- コードのコメントに出てくる `Docs/...` や `CLAUDE.md` は開発中の資料で、ここには入れていません。

## 開発の進め方（AI との分担）

コードの多くは AI に書かせています。使った AI ツールは次のとおりです。

| ツール | 使った所 |
|---|---|
| Claude Code（Anthropic） | 実装の主力。C#・シェーダー・エディタ拡張の実装、リファクタリング、テストの作成と実行、デバッグ。実装方法の調査、アイデアのたたき台、紹介動画の編集と資料の下書き |
| Codex（OpenAI） | 無双系の集団戦の土台、章の通し確認とバグ修正、ボスのエフェクトの組み立てなど |
| Gemini（Google、Antigravity から利用） | 第 2〜6 章を無双系の流れに合わせる作業、祝福の特殊攻撃とエフェクト、操作ガイドの UI、不具合の修正など |
| Unity MCP（MCP for Unity） | AI に Unity エディタを操作させ、シーンの組み立て、動作確認、撮影、テストの実行を自動化 |
| Tripo AI | 主人公の 3D モデルの生成 |
| ACE-Step | 一部の BGM の生成（集団戦、オープニング、スタッフロールなど） |

そのうえで、次のことは自分で決め、自分の手で確かめました。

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

### ボスの AI：動きが単調で、読み合いにならない

- **問題**：最初のボスは、距離や角度の合う技を重み付きの乱数で選んでいました。こちらが何をしても選び方が変わらず、戦いが単調でした。
- **解決**：状態遷移（アニメ・当たり区間・隙）は「体」としてそのまま残し、何をするかを決める「頭脳」を分けて載せました。
  - ビヘイビアツリーで、プレイヤーの隙を優先順に調べます。例えば、ガードを固め続けたらガード不能の重い一撃、回避を繰り返したら溜めて遅らせた一撃、攻撃の振り終わりには出の速い技を選びます。
  - どれにも当てはまらない時は、距離・角度・相手の様子で技に点数を付けて選びます。直前と同じ技は点を下げ、続けて出にくくします。
- **理不尽にしない工夫**：行動を見た瞬間に反応すると、人間離れして見えます。そこで、反応の遅れと割り込みの間隔を入れました。ガード不能の技は、光で予告します。
- **結果**：カエル型のボスで試し、手応えが良くなったのを確かめてから、ほかのボスへ広げました。体の処理を作り直さずに済み、ボスごとの性格や第 2 形態の戦い方は数値の組で変えられます。頭脳は純粋な C# なので、「回避を繰り返した」などの場面を作ってテストできます。
- **コード**：[BossBrain.cs](Assets/_Dev/Features/Boss/Brain/BossBrain.cs)、[FrogBrain.cs](Assets/_Dev/Features/Boss/Brain/FrogBrain.cs)、[BossBrainTests.cs](Assets/_Dev/Tests/Editor/BossBrainTests.cs)

### 敵の群れ：大勢で囲みつつ、理不尽にしない

- **問題**：無双らしく大勢を出したい一方で、全員が好きに攻撃すると、避けようがなくなります。
- **解決**：群れ全体を見る監督役（`HordeDirector`）を置き、2 つのことを決めさせました。
  - **立つ場所**：プレイヤーを囲む輪の上に、今いる角度の順で場所を割り当てます。互いの前を横切らずに囲めます。
  - **攻撃の番**：番を持つ敵だけが攻撃できます。近い敵から間隔を空けて配り、攻撃が終わるか、攻撃を潰されたら返します。近接と射手の番は別に数えます。
- **遊んで直したこと**：
  - 輪に着いた敵が、止まって待つだけだった → 割り当てる場所を少しずつずらし、周りを回り込み続けるようにしました。
  - どこまでも追ってきて、復活した直後にまた囲まれた → 追う範囲を決め、外へ出たら番をすべて回収して持ち場へ戻すようにしました。
- **コード**：[HordeDirector.cs](Assets/_Dev/Features/Grunt/HordeDirector.cs)、[GruntHordePresenter.cs](Assets/_Dev/Features/Grunt/GruntHordePresenter.cs)、[GruntTests.cs](Assets/_Dev/Tests/Editor/GruntTests.cs)

### そのほか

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

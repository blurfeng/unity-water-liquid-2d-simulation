![](Documents/header.gif)

<p align="center">
  <img alt="GitHub Release" src="https://img.shields.io/github/v/release/blurfeng/unity-water-liquid-2d-simulation?color=blue">
  <img alt="Unity" src="https://img.shields.io/badge/Unity-6000.3-black?logo=unity">
  <img alt="Unity" src="https://img.shields.io/badge/Unity-2022.3-black?logo=unity">
  <img alt="GitHub Downloads (all assets, all releases)" src="https://img.shields.io/github/downloads/blurfeng/unity-water-liquid-2d-simulation/total?color=green">
  <img alt="GitHub Repo License" src="https://img.shields.io/badge/license-MIT-blueviolet">
  <img alt="GitHub Repo Issues" src="https://img.shields.io/github/issues/blurfeng/unity-water-liquid-2d-simulation?color=yellow">
</p>

<p align="center">
  🌍
  <a href="./README.md">中文</a> |
  <a href="./README_EN.md">English</a> |
  日本語
</p>

<p align="center">
  📥
  <a href="#upmを使用">インストール</a> |
  <a href="#パッケージをダウンロード">ダウンロード</a>
</p>

# Liquid 2D Simulation - 2D流体シミュレーション
Liquid 2D Simulation は `Unity` 向けの 2D 流体シミュレーションシステムです。すぐに使え、リアルな流体表現を素早く実現できます。  
**自社開発の流体パーティクル物理システム**（SPH デュアル密度ソルバー）を搭載し、**Unity の物理システムに依存しません**。GPU モードでは**数万規模のパーティクル**を簡単に扱いながら、高い効率を維持できます。  
豊富な設定パラメータにより、水・マグマ・石油・泡・砂など、さまざまな質感の流体表現を自由に作成できます。  
`Unity 6` と `Unity 2022.3` の両方に対応しています（それより古いバージョンは未検証です）。

## 💬 サポート
- 不具合報告・機能要望：[GitHub Issues](https://github.com/blurfeng/unity-water-liquid-2d-simulation/issues)。
- 購入・ライセンスなど公開しにくい件：[ablegamesstudio@gmail.com](mailto:ablegamesstudio@gmail.com) へメールでどうぞ。

## 🙏 謝辞
流体物理ソルバーのコアアルゴリズムは主に [SebLague/Fluid-Sim](https://github.com/SebLague/Fluid-Sim) を参考にしました。SebLague に感謝します。

## 📜 目次
- [はじめに](#はじめに)
  - [プロジェクトの特徴](#プロジェクトの特徴)
- [💻 動作環境](#-動作環境)
- [🌳 ブランチ](#-ブランチ)
- [🆓 Free と Pro](#-free-と-pro)
- [🌱 クイックスタート](#-クイックスタート)
  - [1. プラグインのインストール](#1-プラグインのインストール)
  - [2. Renderer Feature の追加](#2-renderer-feature-の追加)
  - [3. 流体パーティクルディスクリプタの作成](#3-流体パーティクルディスクリプタの作成)
  - [4. パーティクルスポナーの作成](#4-パーティクルスポナーの作成)
- [🌊 Renderer Feature 設定ガイド](#-renderer-feature-設定ガイド)
  - [Rendering Layer の設定](#rendering-layer-の設定)
  - [Volume による実行時の変更](#volume-による実行時の変更)
  - [Opacity 不透明度](#opacity-不透明度)
  - [Blur ぼかし](#blur-ぼかし)
  - [Distort 歪み](#distort-歪み)
  - [Edge エッジ](#edge-エッジ)
  - [Pixel ピクセル化](#pixel-ピクセル化)
  - [Lighting ライティング](#lighting-ライティング)
  - [Universal Renderer を使う](#universal-renderer-を使う)
- [💧 流体パーティクル設定ガイド](#-流体パーティクル設定ガイド)
  - [Sprite テクスチャ](#sprite-テクスチャ)
  - [パーティクルのサイズと描画](#パーティクルのサイズと描画)
  - [Material 物理マテリアル](#material-物理マテリアル)
  - [Color Mode カラーモード（Simple / Gradient）](#color-mode-カラーモードsimple--gradient)
  - [Mix Colors 色の混合](#mix-colors-色の混合)
- [🧱 シーンの衝突とブロック](#-シーンの衝突とブロック)
  - [Liquid2DCollider コライダー](#liquid2dcollider-コライダー)
  - [Unity のコライダーをそのまま使う](#unity-のコライダーをそのまま使う)
  - [コライダーの相互作用モード（Push / Submerge）](#コライダーの相互作用モードpush--submerge)
- [🤝 双方向カップリング（流体 ↔ 剛体）](#-双方向カップリング流体--剛体)
  - [Liquid2DRigidbodyBridge ブリッジコンポーネント](#liquid2drigidbodybridge-ブリッジコンポーネント)
- [🧲 フォースフィールド](#-フォースフィールド)
- [💀 デッドゾーンと境界](#-デッドゾーンと境界)
- [📏 流体センサー](#-流体センサー)
- [⛲ パーティクルスポナー設定ガイド](#-パーティクルスポナー設定ガイド)
  - [噴射の制御](#噴射の制御)
  - [揺れとパス移動](#揺れとパス移動)
  - [Timeline で噴射を制御する](#timeline-で噴射を制御する)
- [💾 初期流体とスナップショット](#-初期流体とスナップショット)
  - [シーン開始時からある流体](#シーン開始時からある流体)
  - [スナップショット：セーブとレベルのリセット](#スナップショットセーブとレベルのリセット)
- [👁 Play なしで流体をプレビューする（エディタースクリプト）](#-play-なしで流体をプレビューするエディタースクリプト)
- [🚀 パフォーマンス最適化ガイド（物理）](#-パフォーマンス最適化ガイド物理)
  - [Liquid2DPhysicsConfig コンポーネント](#liquid2dphysicsconfig-コンポーネント)
  - [CPU / GPU ソルブモードの選択](#cpu--gpu-ソルブモードの選択)
  - [パーティクル数と主要なチューニング](#パーティクル数と主要なチューニング)
- [📋 ToDo リスト](#-todo-リスト)


## はじめに
この流体パーティクルシステムを使えば、水・マグマ・石油・泡・砂など、さまざまな質感の 2D 流体を素早くシミュレーションできます。  
本システムは**自社開発の流体パーティクルソルバー**（SPH デュアル密度）を使用し、**Unity の物理システムに依存しません**。パーティクルは純粋なデータであり、パーティクルごとの GameObject を持たないため、大量のパーティクルを効率的にシミュレーションできます。  
ソルブは **CPU / GPU の両モード**に対応します。CPU モードは Job System + Burst をベースとし、GPU モードは Compute Shader を使用してデータを GPU に常駐させ、**数万規模のパーティクル**を簡単に扱いながら高効率を維持できます（Win64 Player の実測で 16 万パーティクルでも約 870 fps。[ベンチマーク](#ベンチマーク) を参照）。  
描画面では、URP の **2D Renderer** と **Universal Renderer**（URP 3D テンプレートの既定のレンダラー）の両方に対応しています。Unity 6 は `Render Graph` フレームワークを用い、`GPU Instance` 方式で流体パーティクルを描画します。`Unity 2022.3` は **Render Graph を使用せず**、従来の命令型 URP レンダーパイプラインで実装しますが、最終的な表現は同じです。  
描画方式は SDF に似た融合効果を生み出し、流体の自然な表現を実現します。  
実際にはパーティクルテクスチャの透明度の重ね合わせとクリッピングによってパーティクルの融合効果を実現しています。厳密な SDF 方式に比べ、この方式は性能と表現のバランスがより優れており、パーティクル数が増えても性能が低下しません。  
![](Documents/mix_1.gif)

### プロジェクトの特徴
| 特徴                              | 説明                                                                                          |
| --------------------------------- | --------------------------------------------------------------------------------------------- |
| 自社開発の SPH 物理               | 純粋データの SPH デュアル密度ソルバー。Unity 物理に依存せず、パーティクルごとの GameObject も不要で、数万規模でも滑らか。 |
| CPU / GPU 両モード                | CPU は Job System + Burst ベース。GPU は Compute Shader でデータを常駐させ、より大規模に対応。プラットフォーム非対応時は自動で CPU にフォールバック。 |
| 豊富な流体マテリアル              | 粘性・表面張力・摩擦・反発・重力スケール・浮力密度などを設定可能。水 / マグマ / 泡 / 砂のプリセットを内蔵。 |
| シーンインタラクション            | 自社製コライダーによる流体ブロック（オブジェクトに付いている Unity のコライダー・Tilemap・スプライトもそのまま使えます）、双方向の剛体カップリング（押し流し / 浮力による浮遊）、フォースフィールド（吸引 / 反発 / 渦）、デッドゾーンによる回収、流体センサー（充填率、液面の高さ、満杯・空のイベント）。 |
| 初期流体とスナップショット        | シーン開始時から任意の形の流体を配置。流体全体を取得・復元し、セーブデータに書き込めるため、レベルのリセットやセーブ／ロードに使えます。 |
| Timeline 制御 | スポナーがいつ噴射するかを Timeline で制御し、流量と噴射力にキーフレームを打てます（Timeline パッケージが必要）。 |
| 複数色空間での混色                | 異なる色の流体が出会うと混色。Oklab / RYB / LinearRgb の 3 種類の混色アルゴリズムに対応。       |
| カラーモード（固定 / グラデーション） | パーティクルの種類ごとに固定色、または速度 / 密度 / 衝撃に応じて HDR グラデーションをサンプリングして着色でき、流動感・泡・波頭の半透明などの動的な色を表現。 |
| URP 2D / Universal / Render Graph | URP 2D Renderer と Universal Renderer に対応し、性能が大幅に向上。Unity 6 は新しい Render Graph フレームワークを使用し、Unity 2022.3 は Render Graph を使わず従来の命令型 URP パイプラインで実装しますが、表現は同じです。                |
| GPU Instance                      | GPU Instance 方式でパーティクルを描画し、一度に大量のパーティクルを描画でき、より多くのパーティクル数に対応。 |
| Volume による実行時変更           | 実行時に Volume を通じて流体パーティクルの描画効果を変更可能。                                  |
| シーンのライティング（任意）       | 2D Renderer では Light2D、Universal Renderer では 3D ライトの影響を受けます。既定はオフ。           |

## 💻 動作環境
- `Unity 6000.3` 以降のバージョン
- **`Unity 2022.3` も完全に対応しています**（[🌳 ブランチ](#-ブランチ) を参照）。ソースコードは**単一ソース設計**で、同一のコードがバージョンマクロにより両方のエンジンバージョンに対応します
- URP の **2D Renderer または Universal Renderer**（[Universal Renderer を使う](#universal-renderer-を使う) を参照）。Built-in と HDRP には対応していません。Unity 6 は Render Graph フレームワークで描画し、Unity 2022.3 は命令型 URP 14 で描画します（Render Graph なし）。最終的な表現は同じです
- シェーダーと互換性のあるプラットフォーム
- GPU ソルブモードはプラットフォームの `Compute Shader` と、頂点シェーダーでのバッファ読み取りが必要です。非対応時は自動的に CPU モードへフォールバックします（実際に使われているモードは `Liquid2DSimulation.ActiveMode`）
- WebGPU（Unity 6、実験的）：GPU モードが動作します。動的リジッドボディへの力とデッドゾーンは 1～3 フレーム遅れて反映され、`gpuReadbackToStore` は非対応です。
- WebGL は**正式サポート外**です：流体は正しく表示されますが、WebGL 2 には Compute Shader がないため CPU モードへフォールバックし、Web ではシングルスレッドで動作するので性能が限られ、数千パーティクル程度にしか向きません。Web では WebGPU を推奨します。
- **XR（VR / AR）には対応していません**：シングルパスステレオ描画を処理していないため、両目の映像が正しくなりません。

### デバイス
プロジェクト開発に使用する機器の情報。  
![](Documents/device.png)

## 🌳 ブランチ
- **main** - メインブランチ。`Unity 6`（URP 17 / Render Graph）向け。ソースコードは**単一ソース設計**で、同一のコードがバージョンマクロにより Unity 6 と Unity 2022.3 の両方に対応します。
- **2022.3** - `Unity 2022.3` バージョンのブランチ（URP 14）。ソースコードはメインブランチからマージされ、**機能はメインブランチと同一で、使い方も同じ**です。更新はメインブランチよりわずかに遅れます。より古いエンジンバージョンで本システムを使う必要がある場合はこのブランチを参照してください。メインブランチとの違いは、内部実装と設定の入口のみです：
  - **描画方式**：Render Graph を使用せず、従来の命令型 URP レンダーパイプラインで実装します。最終的な表現は同じです。
  - **Rendering Layer の設定場所が異なる**：Unity 6 は `Project Settings → Tags and Layers` の `Rendering Layers` で設定します。Unity 2022.3 は `Project Settings → Graphics → URP Global Settings` の `Rendering Layers (3D)` リストで設定します。**入口は異なりますが、使い方は完全に同じです**（[Rendering Layer の設定](#rendering-layer-の設定) を参照）。
  - **プラグインとデモシーン**はメインブランチと同じです。このブランチは Unity 2022.3 用のプロジェクトです。

## 🆓 Free と Pro
本プラグインには Free と Pro の 2 つのエディションがあります：

|                                              | Free                                          | Pro                              |
| -------------------------------------------- | --------------------------------------------- | -------------------------------- |
| 価格とライセンス                             | 無料、MIT オープンソース                      | 有料（低価格、プロジェクト支援の意味も込めて） |
| すべてのランタイム機能（物理、描画、インタラクション、スポナー） | ✓                          | ✓（Free 一式を同梱）             |
| セットアップウィザード、ウェルカムウィンドウ | ✓                                             | ✓                                |
| Pro エディタツール（液体プリセットライブラリ、デバッグ / 調整ウィンドウ、コライダーの一括追加、Scene ビューでの液体の描画、Play なしの液体プレビュー。[Pro ガイド](./README_Pro_JA.md)を参照） | — | ✓                        |
| 入手方法                                     | GitHub（UPM / Releases）、[Asset Store](https://assetstore.unity.com/packages/slug/441370) | [Asset Store](https://assetstore.unity.com/packages/slug/441550) |
| 対応 Unity バージョン                        | Unity 6、Unity 2022.3                         | Unity 6、Unity 2022.3            |

- **Free にはすべてのランタイム機能が含まれます**。Free だけでゲーム内の流体表現をすべて使えます。Pro は制作効率を上げる有料のエディタツール・ワークフロー層で、プロジェクトへの支援にもなります。Pro の使い方は [Pro ガイド](./README_Pro_JA.md) を参照してください。
- **ストアリンク**：[Liquid 2D Simulation（Free）](https://assetstore.unity.com/packages/slug/441370)、[Liquid 2D Simulation Pro](https://assetstore.unity.com/packages/slug/441550)。
- Pro のパッケージには **Free 一式が同梱**されているので、そのままインポートしてください。Free を別途インストールする必要はありません。

> [!IMPORTANT]
> **Git URL（UPM）で Free をインストール済みのプロジェクトに Pro をインポートする場合**は、インポートウィンドウで `Plugins/Liquid2DSimulation` フォルダの**チェックを外し**、Pro 自身のフォルダだけをインポートしてください。外さないと同名のアセンブリ `Liquid2DSimulation` が 2 つでき、コンパイルできません。Pro はアセンブリ名で Free を参照するため、Git URL でインストールした Free のままで問題なくコンパイルできます。

## 🌱 クイックスタート
お好きな方法でプラグインをインストールしたら、デモシーンを見て本システムの使い方を学べます。  
または、以下の手順を 1 つずつ進めてください。
### 1. プラグインのインストール
#### UPMを使用
**Unity 6（main メインブランチ）：**
```
https://github.com/blurfeng/unity-water-liquid-2d-simulation.git?path=Assets/Plugins/Liquid2DSimulation
```

**Unity 2022.3（2022.3 ブランチ）：**
```
https://github.com/blurfeng/unity-water-liquid-2d-simulation.git?path=Assets/Plugins/Liquid2DSimulation#2022.3
```

UPM 経由でプラグインをプロジェクトにインストールします。デモシーンが必要な場合は、以下の方法でインポートしてください。

> [!TIP]
> **どちらのリンクを使うべき？** プラグインは**単一ソース設計**で、どちらのリンクでも同じプラグインコードとデモシーンがインストールされます。Unity 6 も Unity 2022.3 も main ブランチのリンクをそのまま使えます。`#2022.3` は 2022.3 ブランチに固定するだけです。
1. `Window -> Package Manager` を開きます。  
![](Documents/qs_1_1.png)

2. 左上の `+` をクリックし、`Install package from git URL...` を選択します。  
![](Documents/qs_1_2.png)

3. 上記の URL を貼り付けて、`Install` ボタンをクリックします。  
![](Documents/qs_1_3.png)

4. インストール完了後、`Packages` 内に `Liquid2DSimulation` パッケージが表示されます。Samples フォルダをインポートしてデモシーンを確認できます。  
![](Documents/qs_1_4.png)

5. Samples フォルダをインポートすると、`Assets/Samples/Liquid 2D Simulation/./Samples` ディレクトリ以下にデモシーンが表示されます。  
![](Documents/qs_1_5.png)

#### パッケージをダウンロード
パッケージを使ってプラグインをプロジェクトにインストールします。  
[Releases](https://github.com/blurfeng/unity-water-liquid-2d-simulation/releases) ページから最新のパッケージをダウンロードします。  
その後、パッケージをプロジェクトにインポートします。

> [!TIP]
> プラグインにはデモシーンが入った Samples フォルダが含まれています。ここから本システムの使い方を学び始められます。  
> または、以下の手順を 1 つずつ進めて、流体パーティクルシステムをシーンに追加してください。  
![](Documents/qs_2_1.png)

> [!TIP]
> 初回インポート後に**ウェルカムウィンドウ**が開きます（後から `Tools → Liquid 2D Simulation → Welcome` で開けます）。ここからデモシーンやセットアップウィザードを開けます。

> [!IMPORTANT]
> インポートしたデモシーンを削除するときは、**先に URP アセットの Renderer List から** `Liquid2DRenderer2D` / `Liquid2DUniversalRenderer`（デモシーンを開くと追加されます）**を取り除いて**からファイルを削除してください。そうしないと一覧に欠落した項目が残ります。

### 2. Renderer Feature の追加
デモシーンでは Renderer Feature がすでに追加されています。  
自分のシーンで本システムを使う場合は、**セットアップウィザード**の利用をおすすめします：`Tools → Liquid 2D Simulation → Setup Wizard` を開き、「すべて修正」を押したあと、ウィザードに表示されるカメラごとに「修正」を押します（別の Renderer を意図的に使うカメラがあるため、「すべて修正」はカメラを変更しません）。URP アセットとレンダラー（2D Renderer または Universal Renderer）の確認、`Liquid2DFeature` の追加、レンダリングレイヤー（`LiquidObstructor` / `LiquidOccluder`）の作成と割り当て、カメラの Renderer 設定、Volume の確認を行い、開いているシーンのスポナーが使う `NameTag` の Feature が各品質レベルの Renderer にあるかも確認します。設定を書き換える前に変更内容を一覧表示し、確認を求めます。  
現在の Renderer 2D Data または Universal Renderer Data に Liquid2D Feature を手動で追加することもできます。  
![](Documents/rf_1.png)

### 3. 流体パーティクルディスクリプタの作成
流体パーティクルは `Liquid2DParticleDescriptor`（`ScriptableObject`）によって定義します。  
`Project` ウィンドウで右クリックし、`Create -> Liquid2D -> Particle Descriptor` を選んでディスクリプタアセットを作成します。  
![](Documents/lp_1.png)

ディスクリプタのパラメータを設定して、流体パーティクルの外観と挙動を定義します。
- `Radius`：パーティクルの物理半径（ワールド単位）。衝突、接触時の混色、浮力、表示サイズに影響します。粒子の詰まり具合は変わりません。間隔は `Liquid2DPhysicsConfig` の `Target Density` とマテリアルの `TargetDensityScale`、近傍範囲は `Smoothing Radius` で決まります。
- `RenderScale`：描画倍率。描画される表示サイズ = `Radius × 2 × RenderScale`。通常は物理半径よりはるかに大きくして metaball 融合効果を得ます。
- `RenderSettings`：描画設定。`Sprite` テクスチャ、`Material` マテリアル、`Color` カラー（HDR 対応）、`ColorMode` カラーモード（固定色 / グラデーション色、[Color Mode カラーモード（Simple / Gradient）](#color-mode-カラーモードsimple--gradient) を参照）、`NameTag` ネームタグを含みます。
- `Material`：物理マテリアル。粘性・表面張力・摩擦・反発・重力スケール・浮力密度などを定義します（[Material 物理マテリアル](#material-物理マテリアル) を参照）。
- `MixSettings`：混色設定（[Mix Colors 色の混合](#mix-colors-色の混合) を参照）。

プラグインの `./Liquid2DSimulation/Resources/Materials/` および `./Liquid2DSimulation/Resources/Textures/` ディレクトリにマテリアルとテクスチャが用意されており、そのまま使用できます。

### 4. パーティクルスポナーの作成
パーティクルスポナーは、実行時にディスクリプタを流体パーティクルとして噴射する役割を担います。  
シーンに空のオブジェクトを作成し、`Liquid 2D/Gameplay/Liquid 2D Spawner` コンポーネント（`Liquid2DSpawner`）を追加します。  
プラグインの `./Liquid2DSimulation/Resources/Prefabs/` ディレクトリにある `Liquid2DSpawner` プレハブ（UPM 経由のインストール時は `Packages/Liquid 2D Simulation/Resources/Prefabs/` にあります）を直接使うこともできます。これからバリアントを作成してパラメータを変更することをおすすめします。  
![](Documents/ls_1.png)

`Liquid2DSpawner` の `Liquid Particles` リストに 1 つ以上の `Liquid2DParticleConfig` を追加します。各項目は**ディスクリプタ**を参照し、**ウェイト**と**ライフタイム**を設定できます。生成時にはウェイトに応じてディスクリプタがランダムに選択されます。  
詳細は [パーティクルスポナー設定ガイド](#-パーティクルスポナー設定ガイド) を参照してください。

> [!TIP]
> ここまでで、流体パーティクルシステムはすでに動作します。  
> ただし通常はさらに、[Liquid2DCollider コライダー](#liquid2dcollider-コライダー) で流体の流れをブロックし、描画のブロック / 遮蔽レイヤーを設定して、流体がシーンのオブジェクトに正しく遮蔽されるようにする必要があります。

## 🌊 Renderer Feature 設定ガイド
`Liquid2DFeature` Renderer Feature は流体パーティクルを描画し、最終的に流体効果を実現するために使用します。  
以下では主に重要な特徴やパラメータを説明します。より詳細なパラメータは Inspector パネルの Tooltip を直接確認してください。

> [!NOTE]
> `Liquid2DFeature` は、カメラスタックの **Overlay カメラ**、プレビューカメラ（Inspector のプレビュー）、反射プローブのカメラには液体を描画しません。カメラスタックでは Feature を **Base カメラ**の Renderer に置いてください。

### Rendering Layer の設定
Liquid Feature では、流体パーティクルをブロックまたは遮蔽できるオブジェクトを区別するために Rendering Layer を使用します。

> [!NOTE]
> **Rendering Layer の設定入口はエンジンバージョンによって異なりますが、使い方は完全に同じです：**
> - `Unity 6`：`Project Settings → Tags and Layers` の `Rendering Layers` でレンダリングレイヤーを追加 / 命名します。
> - `Unity 2022.3`：`Project Settings → Graphics → URP Global Settings` の `Rendering Layers (3D)` リストでレンダリングレイヤーを追加 / 命名します。
>
> 以下の手順は Unity 6 を例にしています。2022.3 では「レンダリングレイヤーの追加」の手順を上記の場所に置き換えてください。それ以外の操作は完全に同じです。

#### ブロック用 Rendering Layer の追加
1. `Edit -> Project Settings -> Tags and Layers` を開きます。
2. `Rendering Layers` に新しいレイヤー（例：`LiquidObstructor`）を追加します。
![](Documents/rl_4.png)
3. ブロック対象オブジェクトの Sprite Renderer コンポーネントで `Additional Settings -> Rendering Layer Mask` を見つけ、先ほど作成した `LiquidObstructor` レイヤーを選択します。
4. Liquid2DRenderer2D の Liquid2DFeature で `Obstructor Rendering Layer Mask` を見つけ、先ほど作成した `LiquidObstructor` レイヤーを選択します。

> [!TIP]
> GitHub のプロジェクトでは、正しい Rendering Layer Mask を設定済みです。  
> しかし、プラグインを自分のプロジェクトにインポートすると、これらの Rendering Layer は存在しません。  
> それでもデモシーンでは、ブロック対象が流体パーティクルをきちんとブロックしているのが分かります。これは元々正しい Rendering Layer Mask が設定されているためです。  
> エンジンのキャッシュと仕組みにより、それらは引き続き正常に動作します。しかしあなたのプロジェクトでは、これらの Rendering Layer は実際には存在しません。  
> デモシーンの Liquid2DRenderer2D の Liquid2DFeature では、Obstructor Rendering Layer Mask の設定が `Unnamed Layer 1` と表示されます。  
> **解決方法**：セットアップウィザード（`Tools → Liquid 2D Simulation → Setup Wizard`）を実行します。`LiquidObstructor` / `LiquidOccluder` レンダリングレイヤーを最初の空きスロットに作成して Feature に割り当て（2D テンプレートのプロジェクトではデモシーンと同じ第 1 / 2 レイヤー。URP 3D テンプレートでは第 1～7 レイヤーが Light Layer で使われているため第 8 / 9 レイヤーになり、デモシーンは開いたときにレイヤー名でマスクを書き換えます）、上の手動手順を一括で行います。  

> [!IMPORTANT]
> ここでの Rendering Layer は**描画上の遮蔽順序**（流体をオブジェクトの前に描くか後ろに描くか）にのみ影響し、**流体の流れを実際にブロックするわけではありません**。  
> 物理的に流体の流れをブロックするのは [Liquid2DCollider コライダー](#liquid2dcollider-コライダー) です。両者は通常併用が必要です。コライダーで流体をせき止め、Rendering Layer でオブジェクトが正しく流体を遮蔽したり覆われたりするようにします。

#### ブロック
`ブロック`とは、描画上で流体パーティクルをせき止められるオブジェクトのことです。例えば、隔壁・パイプ・容器・地形などです。  
`Renderer Feature` の `ObstructorRenderingLayerMask` にブロック用のレイヤーを設定する必要があります。  
![](Documents/rl_5.png)

その後、シーン内で流体パーティクルをブロックする必要があるすべてのオブジェクトの `Sprite Renderer` コンポーネントの `Additional Settings` で `Rendering Layer Mask` を設定します。  
![](Documents/rl_3.png)

そうしないと、流体パーティクルがこれらのオブジェクトの上に重なってしまいます。  
![](Documents/rl_1.png)

流体パーティクルの描画順序は `RenderPassEvent.AfterRenderingTransparents`、つまり透明オブジェクトの描画後だからです。  
そのため、ブロックレイヤーを正しく設定しないと、流体パーティクルは不透明オブジェクトと透明オブジェクトの上に描画されます。

#### 遮蔽
`遮蔽`とは、流体パーティクルの上に覆い被さるが、その流れはブロックしないオブジェクトのことです。例えば、ガラス瓶の正面や地形の正面などです。  
遮蔽の設定の流れはブロックと同様です。  
`Renderer Feature` の `OccluderRenderingLayerMask` に遮蔽用のレイヤーを設定する必要があります。  
その後、シーン内で流体パーティクルを遮蔽する必要があるすべてのオブジェクトの `Sprite Renderer` コンポーネントの `Additional Settings` で `Rendering Layer Mask` を設定します。  
ただし遮蔽オブジェクトは（物理設定によって）流体パーティクルの流れをブロックせず、流体パーティクルの上に覆い被さります。  
![](Documents/occ_1.gif)

### Volume による実行時の変更
Volume Profile に `Liquid2DVolume` を追加すると、実行時に `NameTag` ごとに対応する Feature の描画設定を上書きできます（`NameTag` は Feature と一致させる必要があります）。
- 有効な項目は、その Feature の描画設定全体を置き換えます。例外は、遮断 / 遮蔽マスクが Nothing の場合で、Feature のマスクがそのまま使われます。Volume から遮断や遮蔽を切りたいときは、どのオブジェクトも使っていないレンダリングレイヤーを選んでください。
- 複数の Volume の項目は `NameTag` ごとにマージされます。同じタグは優先度の高い方が使われ（補間なし）、無効な項目と `Is Active` がオフのコンポーネントの項目は無視されます。ただし優先度の高いコンポーネントの `Is Active` をオフにすると、すべての上書きが無効になります。
- ⚠ Unity 6 の**既定の Volume Profile**（Graphics 設定のものと URP アセットのもの）に書いた Liquid2D の項目は**反映されません**。シーン内の Volume に設定してください。

### Opacity 不透明度
`Opacity Mode` と `Opacity Value` パラメータを設定することで、流体全体の不透明度を制御できます。  
Default モードはパーティクル自体の透明度を変更しません。ぼかし後は内部の色がより不透明に、エッジがより透明に見えます。  
Multiply モードは不透明度とパーティクル自体の透明度を乗算します。  
Replace モードは不透明度をパーティクルに直接適用します。これはパーティクル自体の透明度やぼかし後の透明度も上書きします。  

### Blur ぼかし
ぼかし効果はパーティクル間の融合をより自然にします。  
ぼかしが有効なとき、パーティクルはぼかしの解像度（`Blur → Scale Factor`）に直接描画されます。そのため**ぼかしをオフ（`Iterations` 0）にしても速くはなりません**。全解像度で描画することになり、スマートフォンではかえって遅くなります。  
ぼかしのイテレーション回数とオフセット量がぼかしの強さを決定します。イテレーション回数が多く、オフセットが小さいほど、より良いぼかし効果が得られます。  
SDF 方式ではなくぼかし方式を使っているため、パーティクル数は性能に影響しません。  
![](Documents/blur_1.gif)
#### ぼかしと背景について
ぼかしの原理はピクセルをサンプリングして混ぜることなので、背景の色がぼかしの効果に影響し、最終的に流体のエッジが背景色に近く見えるようになります。  
![](Documents/blur_2.png)

アルゴリズムでこの状況を緩和できますが、完全になくすことはできません。そのため、エッジの色を調整する `blurBgColor` と `blurBgColorIntensity` パラメータが用意されています。  
エッジカラーには流体全体に近い色を使い、強度を 0.5〜0.8 の間に設定すると、より自然な効果が得られます。  
`ignoreBgColor` パラメータをオンにして背景色の影響を無視することもできます（実際には背景色を完全には無視できません）。これは多少の性能コストを増やします。  

### Distort 歪み
歪み効果によって流体の屈折をシミュレートします。流体が透明であれば、その背後の画面が歪む効果が見えます。  
流体が不透明な場合は、この効果をオフにして性能を向上できます。**エントリークラスのスマートフォンでは、まず歪みをオフに**してください。Galaxy A05s では 1 フレームあたり約 10 ms 節約できます。  
![](Documents/distort_1.gif)

### Edge エッジ
`Edge Intensity` と `Edge Color` パラメータによって、流体のエッジの色と幅を制御できます。  
これにより流体のエッジを強調して目立たせたり、フレネルのエッジ効果をシミュレートしたり、発光するエッジを作ったりできます。  
![](Documents/edge_1.gif)

### Pixel ピクセル化
ピクセル化効果を有効にすると、流体パーティクルをピクセル化された表現にできます。  
これにより流体をピクセルアートスタイルのゲームに適用できます。  
![](Documents/pixel_1.gif)
#### PixelBg ピクセル化背景
ピクセル化背景を使うと、流体が覆っている領域もピクセル化され、スタイルがより統一されます。

### Lighting ライティング
`Lighting → Enable` をオンにすると、液体がシーンのライティングの影響を受け、暗いシーンで「光って」見えなくなります。既定はオフで、オフのときの見た目は従来と同じです。Volume で上書きすることもできます。
ライティングがかかるのは**液体本来の色（グラデーション色・泡を含む）とエッジ色**だけです。歪ませた背景、障害物、遮蔽物には二重にかかりません。デモシーン `7 Lighting` では、傾いた仕切り板でできたジグザグの水路を水が流れ下り、色の違う 4 つのライトを通るたびにその色に染まります。底には自ら光る溶岩のプールがあります（溶岩はライティングをオフにした別の Feature を使用）。
- **2D Renderer**（Unity 6）：`Light2D` の影響を受けます（Freeform、Sprite ライト、影を含む）。使われるのは**最上位の Sorting Layer** のライティングです。液体の Sorting Layer が最上位でなく、2 つのレイヤーのライトが異なる場合は、最上位のレイヤーのライティングになります。
- **2D Renderer**（Unity 2022.3）：**非対応**です。スイッチは効果がなく、液体は受光しません。
- **Universal Renderer**（両バージョン対応）：液体を z = 0 のカメラ向きの平面として扱い、メインライトと追加ライト（Forward・Forward+ 対応）の拡散光に環境光を加えます。影とスペキュラーはありません。シーンにライトがないと環境光だけになるため、環境光が非常に暗いと液体も暗くなります（3D オブジェクトと同じ）。

### Universal Renderer を使う
本プラグインは URP の 2D Renderer と Universal Renderer（URP 3D テンプレートの既定のレンダラー）の両方に対応しています。使い方は同じで、`Liquid2DFeature` を Universal Renderer Data に追加するか、セットアップウィザードを実行します。2D Renderer との違い：
- **レンダリングレイヤーの位置**：URP 3D テンプレートでは第 1～7 レイヤーが Light Layer で使われているため、セットアップウィザードは流体用の 2 つのレンダリングレイヤーを最初の空きスロット（通常は第 8 / 9 レイヤー）に作成します。デモシーンはレイヤー名 `LiquidObstructor` / `LiquidOccluder` から実際の位置を調べてマスクを書き換えるので、先にセットアップウィザードを一度実行してからデモシーンを開いてください。
- **デモシーン**：デモシーンを開くと、プロジェクトの既定のレンダラーの種類に応じてカメラに `Liquid2DRenderer2D` または `Liquid2DUniversalRenderer` が設定されます。デモシーンは `com.unity.2d.sprite` パッケージを必要としません。
- **色**：3D テンプレートでは HDR とポストプロセス（Tonemapping、Bloom など）が既定で有効です。流体はポストプロセスの前に描画されるため色がその影響を受け、2D テンプレートより明るく、または灰色がかって見えることがあります。揃えたい場合はポストプロセスか流体の色を調整してください。
- **ライティング**：`Light2D` は 2D Renderer でのみ有効です。Universal Renderer では 3D ライトを使ってください（[Lighting ライティング](#lighting-ライティング) を参照）。
- 障害物・遮蔽物の設定は 2D Renderer と同じく Rendering Layer Mask で行います。


## 💧 流体パーティクル設定ガイド
`Liquid2DParticleDescriptor` ディスクリプタは、ある種類の流体パーティクルのすべての属性を定義する、流体を構成する基本単位です。  
以下では主に重要な特徴やパラメータを説明します。より詳細なパラメータは Inspector パネルの Tooltip を直接確認してください。

### Sprite テクスチャ
流体パーティクルに適切な Sprite を設定することは非常に重要です。これが流体パーティクルの融合効果を決定し、最終的に流体全体の視覚効果を決定します。  
テクスチャのポイントは透明度の設計にあります。中心の透明度が高く、エッジの透明度が低い SDF 効果に似たテクスチャの使用をおすすめします。  
より柔らかいエッジが欲しい場合はガウスぼかしでテクスチャを処理できます。よりシャープなエッジが欲しい場合はハードエッジのテクスチャを使ってください。  
スプライトは単独のテクスチャのほか、`Sprite Mode` が `Multiple` のシートの 1 コマや、Sprite Atlas 内のものも使えます。アトラスに入れる場合は、アトラスの `Allow Rotation` と `Tight Packing` をオフにしてください（新規アトラスではどちらもオン）。オンのままだと隣の画像がパーティクルに混ざったり向きが変わったりすることがあり、コンソールに一度だけ警告が出ます。
#### パーティクルのマテリアル
ディスクリプタの `Material` は必須ですが、使われるのは **CPU モード**だけです。GPU モードはプラグイン自身のシェーダーで描画し、このマテリアルを参照しないため、そこでの変更は反映されません。  
新規マテリアルでプラグインの `Custom/URP/2D/Liquid2DParticle` を選ぶ場合、`Enable GPU Instancing` は気にしなくて構いません。ただし AssetBundle や Addressables から読み込むマテリアルではオンにしてください。自作シェーダーは GPU Instancing に対応し、マテリアルでもオンにする必要があります。必要なのにオフだとビルドで液体が描画されません（エディタでは気付けません）。シートやアトラスのスプライトを使うには、`Liquid2DParticle.shader` と同じように `_SpriteUV`、`_SpriteUVClamp`、`_SpriteQuad` でサンプリングしてください。
#### テクスチャの透明度
パーティクル間の透明度の重ね合わせとクリッピングが、パーティクル融合を実現する鍵です。  
ぼかし効果と組み合わせることで、より自然な流体効果を実現できます。テクスチャ自体の融合がすでに良好ならぼかしをオフにできますが、性能は向上しません（[Blur ぼかし](#blur-ぼかし) を参照）。  
注意点として、パーティクルテクスチャは透明範囲がテクスチャ境界を超えるかどうかを気にしません。むしろ超えることでパーティクルがより早く融合できます。  
円形のテクスチャを使い、テクスチャの境界が透明であると仮定すると、パーティクルが接触してから融合し始めるまでに少し距離があります。  
しかしテクスチャの境界が 0.6 の透明度であれば、パーティクルは接触した時点で融合し始めます。  
![](Documents/sp_1.png)

### パーティクルのサイズと描画
純粋データモデルでは、流体パーティクルは**もはや Unity のコライダーを使用しません**。パーティクルのサイズはディスクリプタ上の 2 つのパラメータで決まります。
- `Radius`：**物理半径**（ワールド単位）。衝突、接触時の混色、浮力、表示サイズに影響します。粒子の詰まり具合は変わりません。間隔は `Liquid2DPhysicsConfig` の `Target Density` とマテリアルの `TargetDensityScale`、近傍範囲は `Smoothing Radius` で決まります。
- `RenderScale`：**描画倍率**。描画される表示直径 = `Radius × 2 × RenderScale`。

通常 `RenderScale` は物理半径よりはるかに大きく設定し（デフォルト 4）、隣接パーティクルのテクスチャを大きく重ねることで、滑らかな metaball 融合効果を得ます。  
表示サイズが小さすぎるとパーティクル間に隙間が見え、大きすぎると流体が「ねっとり」しすぎて見えます。Sprite テクスチャの透明度設計と組み合わせて融合の感触を調整してください。  
![](Documents/co_1.png)

### Material 物理マテリアル
ディスクリプタ上の `Material`（`Liquid2DParticleMaterial`）は、この種類のパーティクルの物理表現を定義します。パラメータを差別化することで、水・マグマ・泡・砂などの異なる媒質をシミュレートできます。  
重要なパラメータ（さらなる詳細は Inspector の Tooltip を参照）：
- `Mass`：質量。力への応答と噴射初速に影響します（初速 = 力積 / 質量）。
- `Viscosity`：粘性。大きいほど粘り気が強く、流れが緩やかになります。水は低く、マグマは高い。
- `Cohesion`：内聚力 / 表面張力。大きいほど塊になりやすく、液滴を形成します。泡は高く、砂は 0。
- `Friction`：摩擦。コライダーと接触する際の接線方向の減衰。砂は高い値で安息角を作ります。
- `Restitution`：反発係数。コライダーと衝突する際の法線方向の反発の強さ。
- `GravityScale`：重力スケール。1 = 通常落下、0 = 浮遊、**負の値 = 上昇**（泡に適しています）。
- `Density`：流体の質量密度。**アルキメデスの浮力比較専用**です（物体の密度がこの値より小さければ浮きます）。堆積密度とは独立しています。
- `TargetDensityScale` / `NearPressureMultiplierScale`：それぞれグローバルな目標密度と近距離圧力をスケールし、単一種類のパーティクルの堆積の緩急と短距離の斥力を微調整します。

マテリアルには **Water（水）/ Lava（溶岩）/ Foam（泡）/ Sand（砂）** のプリセットが内蔵されています。ディスクリプタの Inspector の「マテリアルプリセット」（`Material Preset`）ドロップダウンで選ぶと `Material` の全フィールドが上書きされる（元に戻せる）ので、そこから微調整します。水は低粘性・低張力、溶岩は高粘性・高質量・高密度、泡は高張力・低重力、砂は高摩擦・ゼロ張力です。  
![](Documents/pm_1.png)

### Color Mode カラーモード（Simple / Gradient）
ディスクリプタの `RenderSettings` にある `Color Mode` は、各パーティクルが流体テクスチャに書き込む**ベースカラーの由来**を決定し、2 つのモードがあります。
- **Simple（シンプル、デフォルト）**：単一の `Color`（HDR 対応）を使用し、実行時の [Mix Colors 色の混合](#mix-colors-色の混合) を重ねます。これは従来の挙動です。
- **Gradient（グラデーション）**：各パーティクルの**物理スカラー**（速度 / 密度 / 衝撃）に基づいて HDR グラデーションをリアルタイムにサンプリングして着色し、流動感・泡・波頭の半透明などの動的な色を表現します。このモードでは `Color` は**使用されず**、実行時の**混色にも関与しません**（色は毎フレーム物理量から再計算されます）。  

![](Documents/cm_1.png)

> [!NOTE]
> カラーモードは**パーティクルごと・ディスクリプタ種類ごと**の設定で、Renderer Feature の [Opacity 不透明度](#opacity-不透明度) とは別のレイヤーです。ここではパーティクル**自身**の色を決め、Feature がさらに流体全体に一律の後処理を行います。

#### グラデーションソース（Gradient Source）
Gradient モードでは、`Gradient Source` がどの物理スカラー `t`（0→1）でグラデーションの左端から右端をサンプリングするかを決定します。5 種類のソースが「流動感」と「泡」の 2 大ニーズをカバーします。

| ソース | スカラー `t` の意味 | 代表的な用途 |
| --- | --- | --- |
| **Speed** | 速度の大きさを正規化（`Speed Min~Max`） | 流れが速いほど色がグラデーションの右端に寄り、流速 / 衝撃感を表現 |
| **Density** | 現在の密度欠損（静的、現在の密度のみ参照） | 表面に**常に一層**（ミルクフォーム表面の白など）、内部 → 左端 |
| **DensityWithImpact** | 密度ゲート × 衝撃（密度の上昇率） | **表面付近が急速に圧縮された箇所**のみで発泡（波が砕ける白い泡）、持続後に消退可能 |
| **DensityWithSpeed** | 密度ゲート × 速度（旧 FoamWithSpeed） | 表面付近で**動きが速いほど発泡**、持続後に消退可能 |
| **Impact** | 純粋な衝撃（密度ゲートなし） | **任意の位置**（流体内部を含む）で急速な圧縮が起きると全体が白くなる |

このうち `Density`（静的）は「常に存在する表面色」に適し、`DensityWithImpact` / `DensityWithSpeed` / `Impact` は**動的な泡**で、「生成 → 持続度に応じて累積し消退」という、「空気を巻き込んだ後に徐々に抜けていく」過程を表現できます。

#### 主なパラメータ
- **`Color Gradient`**：HDR カラーグラデーション。`t` に従って左（0）から右（1）へサンプリングします。グラデーション自体の **alpha** が距離場のカバレッジ（流体の形状を決定）として使われます。エディタでは、HDR グラデーションにネイティブでは無い**右クリックのコピー / ペースト**機能を追加しています。
- **`Gradient Opacity`**：**独立した透明度カーブ**（デフォルトは常に 1、コストゼロ）。色と同じ `t` でサンプリングし、**最終的な描画の透明度**にのみ影響し、流体の形状は変えません（グラデーションの alpha と分離）。「波頭は半透明、水体の下部は不透明」など、スカラーに応じて動的に変化する透明度に使えます。  
  ![](Documents/cm_1.gif)
- **`Speed Min` / `Speed Max`**：`Speed` および `DensityWithSpeed` モードの速度正規化の下限 / 上限（ワールド単位/秒）。
- **`Foam Start` / `Foam End`**：`Density` 系 3 モードの密度領域ゲート。⚠ `Foam Start` は**内部 / 水底の密度比のやや下**（水底は通常 ≈1.0、0.95~1.0 を採用）に合わせて内部を除外し、`Foam End` は表面密度より下（通常 ≈0.9、0.8~0.9 を採用）にします。まず `Density` モードでグラデーションを設定して密度分布を観察し、位置を特定するとよいでしょう。
- **`Impact Strength`**：`DensityWithImpact` / `Impact` の衝撃感度。大きいほど発泡しやすくなります（典型値 8~60）。
- **`Impact Rise Min`**：衝撃のデッドゾーン。上昇率の下限を差し引いて「変化がごくわずか」な軽微な擾乱による疑似衝撃を除外します（衝撃波のように見える疑似的な白化を防ぎます）。
- **`Foam Persistence`**：泡の持続度（秒、時定数）。生成後、以後生成されなくてもこの時間をかけて徐々に消退します。波の白い泡 ≈0.4~1.2、ミルク / 洗剤の泡 ≈3~8、ビールの上部の泡 ≈8~20、0 = 持続しない。3 種類の動的ソースのみが使用します。
- **`Foam Persistence Curve`**：**表面度**に応じて持続度を再マッピングするカーブ（乗数、デフォルトは常に 1）。X = 表面度（0 = 水底 / 1 = 水面）、Y = `Foam Persistence` に掛ける倍率。「**水面の泡は持続し、水底の泡は速やかに消散**」に使い、左端に小さい値、右端に大きい値を与えます。
- **`Gradient Smoothing`**：グラデーションの時間的平滑化（流体ごとに独立、デフォルト 0.93）。描画に使う密度と速度にフレームごとの EMA 平滑化を適用し、SPH のフレーム間のばらつきによる色のちらつきを解消します。大きいほど滑らかですが応答は遅くなります。物理には影響しません。

> [!TIP]
> 上記のすべての Gradient パラメータは**色 / 透明度の可視化にのみ影響し、物理は変えません**。`Gradient Opacity` と `Foam Persistence Curve` は常に 1（デフォルト）のとき、チェーン全体がコストゼロで、既存アセットの速度を落としません。

#### 効果の例
- **Speed**：流速に応じて色が変わり、流動感を強調します。  
  ![](Documents/cm_2.gif)
- **Density**：表面に常に一層の泡 / 白い縁ができます（ミルクフォームなど）。  
  ![](Documents/cm_3.gif)
- **DensityWithImpact / Impact**：叩きつけ / 衝撃の箇所で発泡し、静止後は持続度に応じて消退します（波の白い泡）。  
  ![](Documents/cm_4.gif)
- **DensityWithSpeed**：動きが速いほど発泡し、静止後は持続度に応じて消退します（波の白い泡）。  
  ![](Documents/cm_5.gif)

### Mix Colors 色の混合
> [!NOTE]
> 実行時の混色は **`Color Mode = Simple` のときのみ有効**です。`Gradient` モードでは色が毎フレーム物理量から再計算され、混色には関与しません。

ディスクリプタの `MixSettings` 内の `Mix Colors` を有効にすると、異なる色の流体パーティクル同士の色を混合できます。  
2 つのパーティクルの両方が `Mix Colors` を有効にしている場合にのみ、出会ったときに混合し、自身の色を変えます。接触している限り、静止していても混色は続きます。  
![](Documents/mc_1.gif)

設定に応じて、混合速度などの挙動を制御できます。
- `MixColorsSpeed`：混合速度（0 = 混合しない、1 = 瞬時に混合）。
- `MixColorsWithMovement`：パーティクルの運動に応じて混色を加速するか（運動が速いほど混色も速くなります）。

![](Documents/mc_2.png)

> 混色は**ソルバー内部の近傍クエリ**によって行われ（SPH が既に構築した空間構造を再利用して隣接パーティクル間で混色）、**もはや Unity 物理エンジンの接触コールバックに依存しません**。そのため `Reuse Collision Callbacks` を有効にする必要もありません。  
> 混色に使用するカラーアルゴリズムは `Liquid2DPhysicsConfig` の `ColorMixMode` でグローバルに制御され、3 種類に対応します。
> - `Oklab`（デフォルト）：知覚的に均一な色空間での混合。色の遷移が自然です。
> - `Ryb`：RYB 絵の具カラーホイールの混合（青 + 黄 = 緑）。実際の絵の具をシミュレートします。
> - `LinearRgb`：線形 RGB の算術平均（青 + 黄 = 灰）。

## 🧱 シーンの衝突とブロック
新システムは**自社開発のコライダー**を使い、シーンのオブジェクトが流体の流れをブロックできるようにし、従来の Unity `Collider2D` を置き換えます。すでに `Collider2D` があるオブジェクトは、コンポーネントを 1 つ追加するだけでそのまま使えます（[Unity のコライダーをそのまま使う](#unity-のコライダーをそのまま使う)）。

### Liquid2DCollider コライダー
隔壁・パイプ・容器・地形など、流体をブロックする必要があるオブジェクトには、対応するコライダーコンポーネントを追加するだけです（メニュー `Liquid 2D/Colliders/...`）。
- `Liquid2DBoxCollider`：矩形ボックス（回転 OBB に対応）。フィールド `size`。
- `Liquid2DCircleCollider`：円。フィールド `radius`。
- `Liquid2DCapsuleCollider`：カプセル。フィールド `length`、`radius`。
- `Liquid2DPolygonCollider`：ポリゴン。フィールド `points`、`closed`。`closed = true` で中実の凸ポリゴン、`closed = false` で両面の薄壁折れ線となり、複雑な地形に適しています。

コライダーのサイズはオブジェクトのスケールの影響を受け、オブジェクトを移動 / 回転するとコライダーも追従します。  
さらに `Liquid2DEdgeCollider` / `Liquid2DCustomCollider` / `Liquid2DMeshCollider` なども用意されており、Unity の `EdgeCollider2D` / `CustomCollider2D` などの既存コライダー形状をブリッジできます。  
![](Documents/collider_1.png)

> [!TIP]
> 各コライダーには任意の `nameTag` リストがあります。空欄のときは**すべて**のパーティクルに作用し、入力すると**リスト内のいずれかのタグに一致するパーティクルグループのみ**をブロックします（複数タグ可、いずれか一致で作用）。  
> これにより「特定の流体は特定のオブジェクトを通り抜けられる」といった効果を作れます。  
> 注：`int` ビットマスクの制約により、グローバルで異なる `nameTag` の数は最大 32 個です（空のタグも 1 個に数えます）。超過したタグは無視され、一度だけ警告が出力されます。

### Unity のコライダーをそのまま使う
オブジェクトに Unity の `Collider2D` がすでにある場合、形状を設定し直す必要はありません。**同じオブジェクト**に `Liquid2DUnityCollider`（メニュー `Liquid 2D/Colliders/Liquid 2D Unity Collider`）を追加すると、流体は Unity の輪郭に沿って流れます。
- Box、Circle、Capsule、Polygon、Edge、Composite、Tilemap、Custom の 8 種類すべてに対応しています。オブジェクト上のコライダーはすべて有効で、`Offset`、スケール、`Edge Radius` も反映されます。
- 実行時の形状変更（サイズ、`Tilemap.SetTile`、スプライトの差し替え）には自動で追従します。手動の更新は不要です。
- トリガー、無効なコライダー、`Simulated` がオフの `Rigidbody2D` に属するコライダーは流体を止めません。子オブジェクトは対象外です。
- Unity のレイヤー衝突マトリックスと Effector（一方通行の足場など）は無視されます。特定の流体だけを通したい場合は、コライダーの `nameTag` リストを使ってください。
- `Collider2D` がないオブジェクトでは、`SpriteRenderer` のスプライトの物理形状（Sprite Editor の `Custom Physics Shape`）を使います。`Flip`、`Sliced`、`Tiled` にも対応しています。スプライトが非表示でも流体を止めるため、止めたくない場合は本コンポーネントを無効にしてください。

> [!TIP]
> Tilemap は `CompositeCollider2D` と組み合わせてください。
> 1. `CompositeCollider2D` を追加し、`Geometry Type` を `Polygons` に変更します。同時に追加される `Rigidbody2D` は `Static` にしてください（そのままだと地形が落下します）。
> 2. `TilemapCollider2D` を統合します。Unity 6 では `Composite Operation` を `Merge` に、2022.3 では `Used By Composite` をオンにします。
> 3. `Liquid2DUnityCollider` を `CompositeCollider2D` のあるオブジェクトに追加します。
>
> 既定の `Outlines` は厚みのない縁だけで中は空洞のため、非常に速い流体はすり抜けることがあります。`CompositeCollider2D` がなくても動作しますが、タイルが多いと 1 つ変えるたびにカクつき、タイルの形状同士が重なっていると流体が中に閉じ込められることがあります。

### コライダーの相互作用モード（Push / Submerge）
各コライダーは `Collider Mode` フィールドで 2 つの相互作用モードを切り替えられ、流体パーティクルが接したときの挙動を決定します。
- **Push（押し出し、デフォルト）**：コライダーは流体パーティクルを体の外へ押し出し続け、パーティクルは**貫通できません**。隔壁・パイプ・流体容器・地形など、流体を厳密にせき止める必要があるオブジェクトに適しており、従来のデフォルト挙動でもあります。
- **Submerge（水没）**：流体パーティクルはコライダー内部を**通過**できます。コライダーが静止しているときは流体が自然にコライダーを「覆い」、運動しているときは速度に応じて周囲の流体を排除して水しぶきや波紋を生み出しつつ、**双方向カップリングを保持**します（コライダーは依然として流体の抗力と浮力を受けます）。視覚的には流体がコライダーを「水没 / 被覆」する表現となり、水に浮く / 沈む小物に適し、より自然な入水の見え方が得られます。  
![](Documents/collider_mode_1.gif)

Submerge モードでは、流体との相互作用を微調整するための専用パラメータ群が追加で用意されています（このモードでのみ有効）。
- `Submerge Coupling`：変位結合強度（0~1、デフォルト 0.25）。運動中、コライダーは覆っている流体を**自身の速度の逆方向**へ押し、水が物体を回り込んで回流するようにします（物体と水の「位置交換」。上昇する物体では前方の水が下 / 外へ退き、後方が埋め戻します）。コライダーの速度で 0 から漸入するため、**静止時は流体を乱しません**。純散逸で安定し、0.15~0.4 を推奨します。
- `Submerge Splash Strength`：飛沫強度（デフォルト 1、0 = 飛沫なし）。下記の閾値を超えると、コライダーの速度の逆方向へ**非線形に**追加速度を注入して飛沫を生成します（例：水面へ下方向に叩きつけると水が上へ跳ねる）。高速衝突の瞬間のみ有効で、浮遊の安定性には影響しません。
- `Submerge Splash Threshold`：飛沫開始の速度閾値（ワールド単位/秒、デフォルト 4）。コライダーの速度がこの値を超えたときのみ飛沫が発生します——「浮体への力場による擾乱」の速度より**高く**、「自由落下による水面衝突」の速度より**低く**設定します。速度結合の漸入の参照速度でもあります。
- `Submerge Splash Range`：飛沫の漸入速度区間（ワールド単位/秒、デフォルト 6）。飛沫強度が 0 から最大まで増加する速度範囲で、小さいほど早く最強の飛沫に達します。
- `Submerge Fluid Density Threshold`：施力する流体密度の閾値（静止密度に対する比率、デフォルト 0.4、0 = フィルタなし）。SPH 密度がこの値を超える流体パーティクルのみが変位 / 飛沫力を受けます——密な水体 / 水面は密度が高く通常どおり力を受け、空中の孤立した飛沫は密度が低く力を受けないため、空中の物体が近くの水滴を弾き飛ばすのを防ぎます。自由水面は約 0.5、孤立水滴は約 0.1~0.2。0.35~0.45 にすると水面の飛沫は通しつつ孤立水滴を遮れます。

> [!TIP]
> Submerge モードは通常 [Liquid2DRigidbodyBridge ブリッジコンポーネント](#liquid2drigidbodybridge-ブリッジコンポーネント) と併用し、物体が水面に沈む / 浮き上がる、水流に押し流されるといった、より自然な双方向の相互作用を得られます。

## 🤝 双方向カップリング（流体 ↔ 剛体）
流体はシーンのオブジェクトにブロックされるだけでなく、逆にシーン内の `Rigidbody2D` を押すこともでき、押し流しや浮遊などの双方向インタラクション効果を実現します。

### Liquid2DRigidbodyBridge ブリッジコンポーネント
`Rigidbody2D` を持つオブジェクトに、`Liquid2DCollider`（任意の形状）と `Liquid2DRigidbodyBridge` コンポーネントを追加すると、そのコライダーは**動的コライダー**となり、流体が加える反作用力を剛体にブリッジします。  
![](Documents/coupling_1.gif)

主なパラメータ：
- **押し流し（相対速度抵抗）**
  - `dragCoefficient`：抵抗係数。大きいほど流体に押し流されやすくなります。流体が静止しているときこの力は ≈0 で、理由なく物体を押すことはありません。
  - `applyTorque`：接触重心の位置に力を加えてトルクを生み出します（物体が流体とともに転がるようにします）。
  - `maxSpeedChange`：1 ステップあたりの速度変化の上限。瞬間的に過度に加速されるのを防ぎます。
- **浮力（アルキメデスの原理）**
  - `useBuoyancy`：浮力を有効にします。
  - `bodyVolume`：物体の体積（2D 面積）。0 のときは子コライダーの形状から自動的に計算されます。厚みのない縁（`EdgeCollider2D`、`Geometry Type` が `Outlines` の `CompositeCollider2D`）には面積がなく、浮力も働かないため、`Polygons` にするか、ここに手入力してください。
    - 1 つの物体の複数のコライダーが**重なっている**場合、自動計算の体積は大きくなりすぎます（各部分の面積を足し合わせるため）。手動で入力してください。
  - `fullSubmersionContacts`：「完全に水没」とみなすために必要な接触パーティクル数。
  - `submergedLinearDrag` / `submergedAngularDrag`：水没時の線形 / 角度の減衰。

> [!TIP]
> 浮力は物体の**下方**で接触する流体パーティクルのみをカウントし、上部の流体が軽い物体を「跳ね飛ばす」のを防ぎます。  
> 物体の密度（`Rigidbody2D` の質量 / 体積）と流体マテリアルの `Density` の比較で、浮くか沈むかが決まります。

## 🧲 フォースフィールド
フォースフィールドは範囲内の流体パーティクルに追加の力を加え、アトラクター・リペラー・渦・吸水口などの効果を作るのに使います。  
`Liquid 2D/Physics/Force Fields/Liquid 2D Radial Force Field` コンポーネント（`Liquid2DRadialForceField`）を追加すると、オブジェクトの位置を中心に継続的に作用します。  
![](Documents/forcefield_1.gif)

主なパラメータ：
- `radius`：フォースフィールドの作用半径。
- `strength`：フォースフィールドの強度（> 0 で吸引、< 0 で反発）。
- `swirlStrength`：接線方向の渦の強度（> 0 で時計回り、< 0 で反時計回り）。
- `velocityDamping`：範囲内の速度減衰係数。
- `gravityAttenuation`：フォースフィールド内の重力減衰（パーティクルがフォースフィールドに支配されやすくなります）。
- `falloff` / `forceMode`：距離による力の減衰指数とモード（`Falloff` / `Constant`）。
- `nameTag`：空欄ですべてのパーティクルに作用し、入力すると一致するパーティクルグループのみに作用します。

> [!TIP]
> プラグインには `Liquid2DMouseInteractor` も用意されています。これはフォースフィールドのサブクラスで、マウス（左ボタンで吸引、右ボタンで反発）またはタッチ（1 本指で吸引、2 本指で反発。指が触れている間はタッチ優先）でリアルタイムに流体を吸引 / 反発でき、デバッグやインタラクションに便利です。

## 💀 デッドゾーンと境界
`Liquid 2D/Gameplay/Liquid 2D Dead Zone` コンポーネント（`Liquid2DDeadZone`）を使い、シーン内に領域を区切って**パーティクルを回収**します。これは従来の Unity 物理トリガー方式を置き換え、画面外に流れ出たパーティクルが無限に堆積するのを防ぎます。  
主なパラメータ：
- `shape`：領域の形状（Box / Circle / Capsule / Polygon）。`size` / `radius` / `length` / `points` と組み合わせます。
- `boundsMode`：`false` で領域に**入った**パーティクルを破棄、`true` で領域から**出た**（領域外の）パーティクルを破棄し、アクティブな境界として使えます。
- `nameTag`：タグに一致するパーティクルグループのみを回収します。

さらに `Liquid2DBounds` コライダーも用意されており、流体を一定の範囲内に閉じ込める閉じた境界として使えます。

## 📏 流体センサー
`Liquid 2D/Gameplay/Liquid 2D Sensor` コンポーネント（`Liquid2DSensor`）は、領域の中に**流体がどれだけあるか**を測り、流体が入ったとき、空になったとき、設定した割合まで満ちたときにイベントを発生させます。注ぐ、受け止める、液位スイッチといった遊びに使えます。  
デモシーン `8 Sensor`：コップに水を注ぎ、満杯になるとランプが点いて水が止まり、栓が抜けます。流れ切るとランプが消え、栓が戻り、また注ぎ始めます。すべてイベントでつないだもので、スクリプトは書いていません。

領域の形状はデッドゾーンと同じように設定し（`shape` と `size` / `radius` / `length` / `points`）、オブジェクトの移動・回転・スケールに追従します。コップの**内側**を覆うようにしてください。幅と高さはパーティクルの直径の数倍～三十数倍が目安です。小さすぎると不正確になり、大きすぎると飛び散った水滴が過大に数えられるため、大きな水槽は複数のセンサーに分けてください。その他のパラメータ：
- `Name Tags`：これらのタグの流体だけを数えます（複数可）。空ならすべて数えます。コライダーと同じく、タグは全体で 32 種類までです。
- `Threshold`：設定する割合。充填率がこの値に達すると `On Threshold Reached` が発生します。
- `Hysteresis`：ヒステリシス。到達後は、設定値よりさらにこの分だけ下がって初めて `On Threshold Lost` が発生するため、液面が揺れてもイベントが繰り返されません。`Threshold` より小さくしてください（そうでないと空になるまで発生しません）。
- `Events`：上の 2 つに加え、`On Liquid Entered`（空の領域に流体が入った）と `On Liquid Emptied`（パーティクルが 1 つも残っていない）。摩擦のある流体（溶岩・砂）はコップの底に少し残ることがあるため、`On Threshold Lost` を使ってください。

コードから読み取り、購読することもできます：
```csharp
using Fs.Liquid2D;
using UnityEngine;

var sensor = GetComponent<Liquid2DSensor>();
float ratio = sensor.FillRatio;                       // 充填率（0～1）
int total = sensor.ParticleCount;                     // 領域内のパーティクル数
int water = sensor.GetParticleCount(waterDescriptor); // そのうち特定の流体のパーティクル数（ディスクリプタを渡す）
if (sensor.TryGetSurfaceHeight(out float y)) { }      // 液面のワールド Y 座標。液面がなければ false
sensor.OnThresholdReached.AddListener(() => Debug.Log("満杯"));
```

- 充填率は領域のうち流体に覆われた面積の割合で、パーティクル数からは計算しません。流体が静止していれば誤差は通常 5 ポイント以内です。
- 液面の高さの精度は領域の高さの 1/32 です。跳ねた水滴や細く落ちる流れは液面に数えません。領域の半分より幅の広い物体が水中にあると、液面が物体の下に報告されることがあります。
- どちらのソルブモードでも使えます。CPU モードでは同じステップで結果が出ます。GPU モードでは数フレーム（通常 1～3）遅れますが、メインスレッドは GPU を待たず、`GpuReadbackToStore` も不要です。
- コンポーネントを無効にするとイベントなしで 0 に戻ります。`ClearAll` を呼んだとき、または流体がすべて消えたときは、0 に戻してイベントを発生させます。
- オブジェクトを選択すると Scene ビューに領域が描かれ、Play 中は液面と充填率も表示されます。

## ⛲ パーティクルスポナー設定ガイド
`Liquid2DSpawner` パーティクルスポナーは、流体パーティクルを生成するために使い、水道管や噴水のようなものです。範囲を一度に満たすには `Liquid2DRegionSpawner`（メニュー `Liquid 2D/Gameplay/Liquid 2D Region Spawner`）を使います。`Refill Enabled` をオンにすると自動で補充します。  
以下では主に重要な特徴やパラメータを説明します。より詳細なパラメータは Inspector パネルの Tooltip を直接確認してください。

### 噴射の制御
パラメータによって、噴射するパーティクルの流量と勢いを制御できます。
- `flowRate` / `flowRateFactor`：流量（パーティクル / 秒）とその調整係数。
- `ejectForce` / `ejectForceFactor` / `ejectForceRandomRange`：噴射力の大きさ・係数・ランダム範囲（倍率）。
- `nozzleWidth`：ノズル幅。バッチ生成時は幅内に層状に均一に分布します。
- `sizeRandomRange`：パーティクルサイズのランダム範囲。記述子の `Radius` に掛ける倍率です。2 つが同じ値なら固定倍率（例：(2, 2) で常に 2 倍）、(0, 0) は未設定扱い。噴射力の範囲も同様です。

#### 生成パーティクルディスクリプタリスト
`Liquid Particles` で複数の `Liquid2DParticleConfig` を設定できます。各項目は 1 つの**ディスクリプタ**、**ウェイト**、任意の**ライフタイム**の上書きを含みます。パーティクルを生成するたびに、ウェイトに応じてディスクリプタがランダムに選ばれます。  
![](Documents/ls_2.png)

これにより、より多様なパーティクルを使ってマグマなどのより複雑な流体をシミュレートできます。それらは通常、不均一な赤・オレンジ・黄のパーティクルの混合です。  
![](Documents/ls_3.gif)

マグマの設定のコツについて、ここでは `Cutoff` を 0.14 に設定し、流体が透明度の低い部分をより多く保持するようにしています。  
そして `Distort` 効果を有効にします。こうすると、マグマ流体のエッジの透明に近い部分で背景が屈折して歪み、湯気が立ち上るような効果が見られます。

### 揺れとパス移動
移動する水道管 / 噴水をシミュレートするため、スポナーはノズルの揺れとパスに沿った移動に対応します。
- `swingAngleRange` / `swingSpeed`：噴射方向の揺れの角度範囲と速度。
- `moveEnabled` / `moveMode`（`Once` / `Loop` / `PingPong`）/ `moveSpeed` / `waypoints`：スポナーを一連のウェイポイントに沿って移動させます。

### Timeline で噴射を制御する
プロジェクトに Timeline パッケージ（`com.unity.timeline`）が入っていれば使えます。入っていなくても他の機能には影響しません。
1. Timeline ウィンドウで `+` をクリックして `Liquid 2D/Liquid 2D Spawner Track` を選び、スポナーをトラックへドラッグします。スポナーの `Start On Awake` はオフにするのがおすすめです。
2. トラックを右クリックして `Liquid 2D Spawner Clip` を追加します。クリップの間だけ噴射し、開始遅延は待ちません。

- クリップの `Factors` には `Flow Rate Factor` と `Eject Force Factor` があり、クリップの間はスポナー自身の同名の係数の代わりに使われます。キーフレームも打てます。重なったクリップの間では滑らかに変わり、噴射はやり直しになりません。クリップにイーズイン・アウトを付けると、流量が 0 から増え、0 まで減ります。
- Timeline が停止、一時停止、または終了すると（`Wrap Mode` が `Hold` の場合も）噴射が止まり、2 つの係数はクリップに入る前の値に戻ります。
- スポナーの `Duration` と `Max Spawn Count` はそのまま働きます。自ら止まった後はそのクリップの間は噴射せず、次のクリップ、`Loop` の次の周、または一時停止からの再開時に再び始まります。生成数は累計なので、数え直すには `ResetSpawnCount()` を呼んでください。
- 開始と停止のずれは物理ステップ 1 回分以内です。フレームレートが物理の頻度より低いときは、最大 1 フレームずれます。
- 複数のトラックや Director が同じスポナーにバインドされている場合、先にクリップに入ったものがそのクリップの終わりまで制御します。
- 噴射するのは Play モードだけです。編集モードのプレビューやスクラブでは噴射せず、シーンも変わりません。
- 一時停止には `director.Pause()` を使ってください。速度を 0 にした場合（`GetRootPlayable(0).SetSpeed(0)`）、Timeline は再生中とみなされ、噴射が続きます。親の Timeline が `Hold` で末尾に留まっていて、その中の子 Timeline がまだ終わっていない場合や、`Update Method` が `Manual` で `Evaluate()` を呼ばなくなった場合も同じです。`Manual` では、最初に一度 `Play()` を呼ばないと噴射しません。

Timeline を使わない場合、スクリプトから `StartSpawnImmediately()` を呼ぶと開始遅延を飛ばしてすぐに始められます。引数がないので、ボタンなどのイベントからも直接選べます。

## 💾 初期流体とスナップショット

### シーン開始時からある流体
`Liquid 2D/Gameplay/Liquid 2D Initial Particles` コンポーネント（`Liquid2DInitialParticles`）は、あらかじめ配置したパーティクルアセット（`Liquid2DParticleAsset`）を生成します。形は自由です。生成時点のオブジェクトの位置・回転・反転に従って配置されます。  
アセットを作る一番簡単な方法：Play に入り、流体が望みの状態になったら、コンポーネントの Inspector で `現在の流体をアセットとして保存…` をクリックします。Play 終了後、そのアセットを `Particles` にドラッグし、元の流体を出していたスポナーは無効にしてください（そのままだと次の Play で二重になります）。スクリプトから `Liquid2DParticleAsset.SetParticles` で書き込むこともできます。隣り合うパーティクルを `descriptor.Material.GetRestSpacing(Liquid2DSimulation.Params.TargetDensity)` だけ離せば、開始直後に弾けません（`Start` 以降で取得してください。`Awake` の時点では `Liquid2DPhysicsConfig` がまだ適用されていないことがあります）。

- コンポーネントは `Start` で生成します。シーンの切り替え時にスナップショットを復元した場合、初期流体は二重にならず置き換えられます。自分で制御したい場合はコンポーネントを無効にして `Spawn()` を呼んでください。再度呼ぶと、前回生成した分を先に取り除きます。`Clear()` は自身が生成した分だけを取り除きます。
- GPU モードでは、ゲームの一時停止中（`timeScale = 0`）に `Spawn()` を呼ぶと、描画は再開後に変わります。一時停止中にその場で流体を入れ替えるには、スナップショットを復元してください。
- オブジェクトのスケールはパーティクルの間隔だけを変え、大きさは変えないため、通常は 1 のままにしてください。

### スナップショット：セーブとレベルのリセット
`CaptureSnapshot` でこの瞬間の全流体を取得し、`RestoreSnapshot` でいつでも、何度でも復元できます。位置・速度・色・大きさ・残り寿命・泡は取得時と同じで、描画は同じフレームで切り替わり、ちらつきません。

```csharp
using System.IO;
using Fs.Liquid2D;
using UnityEngine;

public class Checkpoint : MonoBehaviour
{
    [SerializeField] private Liquid2DParticleDescriptor[] _liquids; // ゲームで使うすべてのディスクリプタ
    private Liquid2DParticleSnapshot _snapshot;
    private static string FilePath => Path.Combine(Application.persistentDataPath, "liquid.bytes");

    // チェックポイント：メモリに保持します。
    public void Save() => Liquid2DSimulation.Instance.CaptureSnapshot(s => { if (s != null) _snapshot = s; });
    public void Load() { if (_snapshot != null) Liquid2DSimulation.Instance.RestoreSnapshot(_snapshot); }

    // セーブデータ：コールバックの中で書き込みます。GPU モードでは、メソッドが戻った時点でスナップショットはまだ届いていません。
    public void SaveToFile() => Liquid2DSimulation.Instance.CaptureSnapshot(s => { if (s != null) File.WriteAllBytes(FilePath, s.ToBytes()); });
    public void LoadFromFile() => Liquid2DSimulation.Instance.RestoreSnapshot(Liquid2DParticleSnapshot.FromBytes(File.ReadAllBytes(FilePath), _liquids));
}
```

- GPU モードでは数フレーム（通常 1～3）遅れてコールバックされますが、内容は呼び出した瞬間のもので、メインスレッドは GPU を待ちません。読み取りに失敗すると `null` が渡されます。
- `OnApplicationPause` や `OnApplicationQuit` でセーブする場合は次のフレームが来ないことがあるため、`waitForGpu: true` を渡してください。メインスレッドが GPU を待ち、その場でコールバックします（WebGPU は待てません）。まだコールバックされていない以前のスナップショットは先に順番どおり渡されるため、同じファイルに書き込む場合は最新のものが残ります。
- スナップショットに含まれるのは**流体だけ**です。剛体・スポナー・乱数・ソルバーのパラメータは自分で保存してください。`Refill Enabled`（自動補充）がオンの `Liquid2DRegionSpawner` は、復元後に自分の領域が空になったとみなして補充し直すため、スナップショットを復元するシーンではオフにしておいてください。
- **シーンの切り替え時にロードする場合**：`SceneManager.sceneLoaded` の中、`yield return SceneManager.LoadSceneAsync(…)` の後、新シーンのスクリプトの `Awake`・`Start` のどこで復元してもかまいません。復元した流体はシーン切り替え時のクリアで消えず、新シーンの初期流体（`Liquid2DInitialParticles`、`Liquid2DRegionSpawner` の `Spawn On Start`）も重なりません。`SceneManager.LoadScene` がシーンを切り替えるのは次のフレームなので、直後に復元しないでください（クリアされます）。
- 復元されるのは新しいパーティクルで、以前のハンドルはすべて無効になります。
- バイト列にはディスクリプタのアセット名だけが記録されます。流体の名前は重複させず、セーブ後は改名しないでください。読み込み時に見つからないディスクリプタの流体は警告を出してスキップされます。破損したデータや、より新しい版のプラグインで保存されたデータでは `System.IO.InvalidDataException` が発生します。1 粒子 60 バイトで、1 万個で約 600 KB です。必要なら自分で圧縮してください。

## 👁 Play なしで流体をプレビューする（エディタースクリプト）
`Liquid2DEditorPreview` は編集モードで開いているシーンを使ってシミュレーションし、Scene ビューと Game ビューに表示します。Pro の「液体をプレビュー」パネルもこれを使っています。エディター専用なので、スクリプトは `Editor` フォルダに置いてください。シーンは変更されず、停止するとすべて元に戻ります。

```csharp
using Fs.Liquid2D;
using UnityEditor;

public static class LiquidPreviewMenu
{
    private static double _last;

    [MenuItem("Tools/Toggle Liquid Preview")]
    private static void Toggle()
    {
        EditorApplication.update -= Tick;
        if (Liquid2DEditorPreview.IsRunning) { Liquid2DEditorPreview.Stop(); return; }
        if (!Liquid2DEditorPreview.Start()) return; // Play モードと Prefab Mode ではプレビューできない
        _last = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (!Liquid2DEditorPreview.IsRunning) { EditorApplication.update -= Tick; return; } // 保存、シーンの切り替え、Play の開始で自動停止する
        double now = EditorApplication.timeSinceStartup;
        Liquid2DEditorPreview.Advance((float)(now - _last));
        _last = now;
    }
}
```


## 🚀 パフォーマンス最適化ガイド（物理）
以下の対策は、さまざまな規模で最適な性能を得るのに役立ちます。

### Liquid2DPhysicsConfig コンポーネント
`Liquid2DPhysicsConfig` コンポーネント（メニュー `Liquid 2D/Systems/Liquid 2D Physics Config`）は、ソルバーのグローバルパラメータ・ソルブモード・パーティクル上限・物理ステップなどを一元管理し、`Awake` 時に自動的に適用します。シーン内の任意の常駐オブジェクトに取り付けるだけです。  
より詳細なパラメータの説明は、各フィールドの Inspector Tooltip を参照してください。

> [!IMPORTANT]
> これらの設定は静的フィールドに書き込まれる**グローバル**なもので、後で読み込む `Liquid2DPhysicsConfig` のないシーンにも引き継がれます。自動適用するコンポーネントはシーンに 1 つにしてください。2 つ以上あると最後に実行されたものが有効になり、警告が出ます。

### CPU / GPU ソルブモードの選択
コンポーネントの `Mode` フィールドがソルブのプラットフォームを決定します。**明確な理由がない限り GPU モードをおすすめします。ただし、エントリークラスのスマートフォン向けでパーティクルが 2,000～3,000 個程度なら、まず CPU モードを試してください**（[ベンチマーク](#ベンチマーク) を参照）。
- **GPU モード（デフォルト、推奨）**：Compute Shader で駆動し、パーティクルデータを GPU に常駐させます。CPU モードよりはるかに高性能で、数万規模のパーティクルを簡単に扱えます。プラットフォームが Compute Shader をサポートしない場合は自動的に CPU モードへフォールバックします。
- **CPU モード**：Job System + Burst で駆動します。Compute Shader を本当に使えないプラットフォームや、CPU 側のパーティクルデータを確実に読み取る必要があるデバッグシナリオに適しています。

> [!WARNING]
> GPU モードではパーティクルデータが GPU に常駐し、**CPU 側のデータはデフォルトで古い**状態です。`Liquid2DSimulation.Instance` の API は次のようになります。  
> - 通常どおり使える：`Spawn`、`Despawn`、`ClearAll`、`IsAlive`、`CaptureSnapshot`、`RestoreSnapshot`、生存数の統計。既存のパーティクルの変更：`SetPosition`、`SetVelocity`、`AddVelocity`、`SetColor`（次の物理ステップから反映）、`SetLifetime`（今から何秒で消えるか。0 は期限なしなので、すぐ消すには `Despawn` を使ってください）。  
> - 古い値が返る：`GetPosition`、`GetVelocity`、`Store.GetColor`。エディターで `Liquid2DDebugGizmos` を表示している間は自動で読み戻すため最新の値になりますが、フレームレートが下がります。ビルドでは読み戻さないので、エディターでの結果をあてにしないでください。  
> - 書き込んでも効果がない：`Store` の `SetPosition`、`SetVelocity`、`AddVelocity`、`SetColor`。`Liquid2DSimulation.Instance` にある同名のメソッドを使ってください（両モードで有効）。範囲内のパーティクルをまとめて押すには、[フォースフィールド](#-フォースフィールド)コンポーネントが手軽です。  
> - 領域内の流体の量や液面の高さを知るのに、パーティクルを読む必要はありません。[流体センサー](#-流体センサー)コンポーネントを使ってください（GPU モードでも使えます）。  
>
> GPU モードでこれらのデータを読み取る必要がどうしてもある場合は `GpuReadbackToStore` を有効にできますが、これは**同期的な GPU→CPU の停止**を伴いコストが大きいため、**本番環境ではオフのままにしてください**。  
> 描画（Renderer Feature）は GPU バッファを直接読み取るため、この影響を受けません。

### ベンチマーク
Win64 Player での実測：i7-10700K + RTX 3080、Direct3D 12、1920×1080 ウィンドウ、垂直同期オフ・フレームレート上限なし、Unity 6000.3。シーンは DevScene の描画設定を使い、N 個のパーティクルを容器に静止した状態で敷き詰めています。固定ステップ 0.02 s、サブステップ 3。各段階は 3 秒ウォームアップしてから 5 秒計測し、表は 3 回の中央値です。デスクトップと WebGPU の値は 1.6.0 より前の計測で、その後は再計測していません。

| パーティクル数 | GPU モード | CPU モード |
| ---: | ---: | ---: |
| 2,000 | 1141 fps | 917 fps |
| 5,000 | 1130 fps | 652 fps |
| 10,000 | 1130 fps | 337 fps |
| 20,000 | 1089 fps | 129 fps |
| 40,000 | 1060 fps | 15 fps（スローモーション） |
| 80,000 | 983 fps | — |
| 160,000 | 870 fps | — |

- GPU モードでは 16 万パーティクルでも、メインスレッドは 1 フレームあたり約 0.45 ms です。
- CPU モードのコストは主に SPH の解算で、パーティクル数に応じて急速に増えます。4 万パーティクルではフレームレートが約 17 fps を下回り、`MaxStepsPerFrame` が物理ステップをスキップし始めるため、流体はスローモーションになります。15 fps を下回った後の段階は計測していません（「—」）。
- これはハイエンドのデスクトップ PC で静止パーティクルを計測した値で、桁の目安にすぎません。実際のフレームレートはシーンの内容とターゲット機種によって変わるため、ターゲット機種で計測してください。
- WebGPU（実験的、同じマシンの Chrome、960×600 キャンバス、ブラウザの上限 60 fps、参考値）：GPU モードは 2,000～160,000 パーティクルまで 60 fps を保ち、メインスレッドは 1 フレームあたり約 2.3 ms です。CPU モードは 2,000 パーティクルで約 47 fps、5,000 パーティクルで約 7 fps です。Web では Job がシングルスレッドで動くためです。WebGPU のない WebGL は CPU モードにフォールバックするため、数千パーティクル程度の規模に向いています。
- Android 実機（Firebase Test Lab、Game Loop、Unity 6000.3、Vulkan、全画面 約 2340×1080、上表と同じベンチマークシーン、参考値）：

  | 機種（GPU） | GPU モード | CPU モード |
  | --- | --- | --- |
  | Galaxy S24（Adreno 750） | 2,000～160,000 パーティクルで 30 fps（この機種のフレームレート上限） | 10,000 で 30 fps、20,000 で約 20 fps、40,000 で約 8 fps |
  | Pixel 9（Mali-G715） | 2,000～80,000 パーティクルで 30 fps（この機種のフレームレート上限）、160,000 で約 27 fps | 5,000 で 30 fps、10,000 で約 25 fps、20,000 で約 8.5 fps |
  | Galaxy A54 5G（Mali-G68） | 2,000～20,000 で約 59 fps（この機種のフレームレート上限は 60）、40,000 で約 37 fps、80,000 で約 14 fps | 5,000 で約 53 fps、10,000 で約 15 fps、20,000 で約 7.5 fps |
  | Galaxy A32（Mali-G52） | 2,000 で約 29 fps、5,000 で約 26 fps、10,000 で約 22 fps、20,000 で約 14 fps | 2,000 で約 31 fps、5,000 で約 10.5 fps |
  | Galaxy A05s（Adreno 610） | 2,000 で約 22～29 fps、5,000 で約 16～22 fps | 2,000 で約 16～35 fps、5,000 で約 9～33 fps |

  Pixel 9 は 1.8.0、そのほかは 1.7.0 の値です。S24、A54、A32、A05s は 1.8.0 と 1.8.1 でも測り直しましたが、目立った差はありませんでした。A05s は計測のたびに速度が変わるため、これらのバージョンで複数回計測した範囲を示しています。

- **エントリークラスのスマートフォンで 2,000～3,000 パーティクルまでなら、まず CPU モードを試してください**：こうした GPU は描画だけで手一杯です。CPU モードは解算を CPU の各コアに分担させるため、パーティクルが少ないうちはこちらのほうが速いことがよくあります。それ以上は機種によります：5,000 パーティクルでは、A32 は GPU モードのほうがずっと速くなります。計測のたびに速度が変わる端末もあり、CPU モードで特に目立ちます（上の表の A05s）。対象端末で両方のモードを何度か試してください。
- GPU モードでは、シーンにデッドゾーンや動的リジッドボディがあると、メインスレッドが物理ステップごとに GPU の完了を待ちます。`GpuAsyncReadback` をオンにすると（コードから `Liquid2DSimulation.GpuAsyncReadback` を設定することもできます）待たなくなり（GPU が 3 フレーム遅れたときだけ待ちます）、A05s の 2,000 パーティクルではメインスレッドの時間が 1 フレームあたり約 43 ms から約 22 ms に下がり、フレームレートは約 23 fps から約 29 fps に上がります。代わりに結果が最大 3 フレーム遅れます。パーティクルはデッドゾーンに入ってから数フレーム後に消え、リジッドボディが受ける流体力も数フレーム前のものになります。浮力はその間のリジッドボディの移動量で補正されるため、浮体はオフのときと同じように静止します（弾む回数は減り、深い所からの浮上は少し遅くなります）。`Push` コライダーを使う非常に軽い物体は少し大きめに揺れるので、気になる場合は `Submerge` を使ってください。既定はオフです。

### パーティクル数と主要なチューニング
- **`MaxParticlesPerTag`（nameTag ごとの生存上限）**：GPU モードではパーティクル数にほぼ上限がありません（VRAM の制約のみ）。ターゲット機種でのテストで性能が不足すると感じたときにのみ、このパラメータで生存数を制限することを検討します（0 は無制限）。上限を超えると、そのグループ内の最も古いパーティクルが自動的に回収されます。逃げ出したパーティクルを回収してシーンをきれいに保つために、[デッドゾーン](#-デッドゾーンと境界) との併用をおすすめします。
- **`ClearOnSceneLoad`（シーン切替時に粒子をクリア、既定オン）**：シミュレーション単例はシーンをまたいで常駐します。Single モードでシーンをロードすると前のシーンのパーティクルを自動でクリアし、Additive ロードでは保持します。パーティクルを次のシーンへ持ち越したい場合はオフにしてください（コードから `Liquid2DSimulation.ClearOnSceneLoad` を設定することもできます）。クリアは新シーンの `Awake` / `OnEnable` の後、`Start` の前に行われるため、新シーンの `Awake` / `OnEnable` で生成したパーティクルも消えます。`Start` で生成してください。このとき `RestoreSnapshot` で復元した流体は消えません。
- **`MaxStepsPerFrame`（1 フレームあたりの解算ステップ上限、既定 3）**：フレームレートが低いと Unity は 1 フレームで複数の `FixedUpdate` を追いかけ実行し、解算が固定ステップより遅いと雪だるま式に重くなります。上限を超えたステップは解かず、過負荷時の流体は止まらずスローモーションになります。スキップしたステップでは粒子は動かず、剛体に流体力も与えません。固定ステップ 0.02 なら約 17 fps 以上では発動しません。`Time.timeScale` で早送りすると 1 フレームの物理ステップ数が増えるため、`timeScale ÷ フレームレート ÷ 固定ステップ`（切り上げ）以上にしてください（60 fps の 4 倍速なら 4）。足りないと流体だけ遅れます。0 で無制限（コードから `Liquid2DSimulation.MaxStepsPerFrame` を設定することもできます）。
- **`RenderInterpolation`**：描画補間（既定オフ）。パーティクルは物理ステップ（既定で毎秒 50 回）でしか動かないため、リフレッシュレートの高い画面や、省電力のために Fixed Timestep を大きくした場合は流れがカクつきます。オンにすると直近 2 ステップの位置の間を補間して毎フレーム動きますが、描画が 1 物理ステップ（既定 20 ミリ秒）遅れます。影響するのは描画だけで、衝突・力・`GetPosition` は変わりません。液体に浮く・触れるリジッドボディは `Rigidbody2D` の `Interpolate` もオンにしてください。オフのままだと物体と水面が 1 ステップずれます。コードから `Liquid2DSimulation.RenderInterpolation` を設定することもできます。
- **`Substeps`（サブステップ数）**：各固定物理ステップを細分するサブステップ数。大きいほど安定します（高速 / 高圧でも貫通や爆発が起きにくい）が、コストも大きくなります。既定の物理ステップ（0.02 秒）では **2 以上**にしてください。1 だとさらさらした液体が飛び散ります。
- **`MaxSpeed`（最大速度）**：パーティクルの速度上限を制限し、圧力の爆発による速度の暴走を防ぎます（0 = 無制限、噴射力の 3〜5 倍を推奨）。
- **`SmoothingRadius (H)`、`TargetDensity`、`PressureMultiplier`、`NearPressureMultiplier`、`ViscosityStrength` などのグローバル SPH パラメータ**：流体全体の圧縮性・弾性・粘り気を決定し、安定性とコストに影響します。詳細は Tooltip を参照してください。`SmoothingRadius` と `TargetDensity` が大きいほど 1 パーティクルあたりの近傍が増えて遅くなります：A05s の GPU モードでは、2,000 パーティクルが半径 0.35（既定）、0.7、1 で約 30、20、12 fps です。GPU モードで 1 パーティクルが数える近傍は最大 1024 個で、両者が大きすぎて足りなくなる可能性がある場合（例：密度 55 で半径が約 1.2 超）、Physics Config の Inspector に警告が表示されます。
- **`overrideFixedTimestep` / `fixedTimestep`**：物理周波数（`Time.fixedDeltaTime`）を一括で上書きできます。物理周波数を下げると毎秒のソルブ回数が減りますが、物理の滑らかさと高速時の安定性が低下します。上書きしない Physics Config のシーンに切り替えると元の値に戻ります（その間に自分のスクリプトで変更した場合は、その値のままです）。


## 📋 ToDo リスト
- **物理システム**
  - 流体パーティクル間のより豊かな相互作用：粘性・張力・温度などをさらにシミュレートし、石油・蜂蜜・煙などより多くの媒質を表現する。
  - より多くのフォースフィールドとインタラクションの種類（方向性フォースフィールド、風、爆発の衝撃波など）。
- **描画 / ツール**
  - GPU モードと CPU モードの間で、混色などの細部のさらなる整合。
  - より充実したエディタのデバッグ・可視化ツール。

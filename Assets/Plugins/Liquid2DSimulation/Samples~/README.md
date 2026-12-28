# Liquid 2D Simulation - 2D流体模拟

Liquid 2D Simulation 是一款用于 Unity 的2D流体模拟系统。\
Liquid 2D Simulation is a 2D fluid simulation system designed for Unity.\
Liquid 2D Simulation は、Unity 向けに設計された 2D 流体シミュレーションシステムです。

## 📚 文档
使用文档请参考 GitHub: \
please refer to the documentation on GitHub: \
ドキュメントについては、GitHub を参照してください: \
https://github.com/blurfeng/unity-water-liquid-2d-simulation

## 🌱 使用演示场景
打开演示场景时，会按工程默认渲染器的类型（2D Renderer 或 Universal Renderer）选用示例自带的 `Liquid2DRenderer2D` 或 `Liquid2DUniversalRenderer`，自动加入 UniversalRP Asset 的 Renderer List，并让场景相机使用它；工程的默认渲染器不会被改动。示例的阻挡 / 遮挡渲染层会按层名 `LiquidObstructor` / `LiquidOccluder` 改写成本工程里的实际位号（URP 3D 模板里通常是第 8 / 9 层），所以请先运行一次配置向导（`Tools → Liquid 2D Simulation → Setup Wizard`）再打开演示场景。示例 `7 Lighting` 演示液体受光（2022.3 的 2D Renderer 不支持液体受光）。示例 `8 Sensor` 演示液体传感器：往杯子里倒水，倒满就亮灯，全部用传感器的事件连出来。

When a demo scene opens, the bundled `Liquid2DRenderer2D` or `Liquid2DUniversalRenderer` is picked to match the type of the project's default renderer (2D Renderer or Universal Renderer), added to the Renderer List of the UniversalRP Asset automatically, and used by the scene's cameras; the project's default renderer is left unchanged. The samples' obstructor / occluder rendering layers are rewritten by the layer names `LiquidObstructor` / `LiquidOccluder` to where this project actually has them (usually layers 8 / 9 in the URP 3D template), so run the Setup Wizard (`Tools → Liquid 2D Simulation → Setup Wizard`) once before opening the demo scenes. The `7 Lighting` sample shows lit liquid (lit liquid is not supported by the 2D Renderer on 2022.3). The `8 Sensor` sample shows the liquid sensor: water fills a cup and a lamp lights up when it is full, all wired with the sensor's events.

デモシーンを開くと、プロジェクトの既定のレンダラーの種類（2D Renderer または Universal Renderer）に合わせて同梱の `Liquid2DRenderer2D` または `Liquid2DUniversalRenderer` が選ばれ、UniversalRP Asset の Renderer List に自動的に追加されて、シーンのカメラで使用されます。プロジェクトの既定のレンダラーは変更されません。サンプルの障害物 / 遮蔽物レンダリングレイヤーは、レイヤー名 `LiquidObstructor` / `LiquidOccluder` でこのプロジェクトの実際の番号（URP 3D テンプレートでは通常第 8 / 9 レイヤー）に書き換えられるため、デモシーンを開く前にセットアップウィザード（`Tools → Liquid 2D Simulation → Setup Wizard`）を一度実行してください。サンプル `7 Lighting` では受光する液体を見られます（2022.3 の 2D Renderer は液体の受光に非対応）。サンプル `8 Sensor` は液体センサーの例です。コップに水を注ぎ、満杯になるとランプが点きます（すべてセンサーのイベントで接続）。

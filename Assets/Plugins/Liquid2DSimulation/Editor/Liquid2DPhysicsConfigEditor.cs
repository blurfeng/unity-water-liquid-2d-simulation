using UnityEditor;
using UnityEngine;
using static Fs.Liquid2D.Editor.Liquid2DEditorUtility;

namespace Fs.Liquid2D.Editor
{
    /// <summary>
    /// <see cref="Liquid2DPhysicsConfig"/> 的自定义 Inspector：平滑半径或目标密度大到 GPU 模式算不完邻居时给警告。
    /// Custom inspector for <see cref="Liquid2DPhysicsConfig"/>: warns when the smoothing radius or target density is too large for GPU mode to count all neighbors.
    /// <see cref="Liquid2DPhysicsConfig"/> のカスタム Inspector：平滑核半径や目標密度が大きすぎて GPU モードで近傍を数えきれない場合に警告する。
    /// </summary>
    [CustomEditor(typeof(Liquid2DPhysicsConfig))]
    [CanEditMultipleObjects]
    public class Liquid2DPhysicsConfigEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.UpdateIfRequiredOrScript();
            string warning = targets.Length > 1 ? null : NeighborLimitWarning(serializedObject); // 各组件的值不同，多选时不显示。 // Values differ per component, so hidden in multi-edit. // 値がコンポーネントごとに異なるため複数選択では表示しない。
            DrawDefaultInspector();
            if (warning != null) EditorGUILayout.HelpBox(warning, MessageType.Warning);
        }

        /// <summary>
        /// 这份 Physics Config 的参数对 GPU 模式的邻居上限来说太大（<see cref="SphGpuSolver.MaxNeighbors"/>）时返回警告文字，否则返回 null。CPU 模式没有上限，也返回 null。
        /// 要在画字段之前取、画完之后显示：拖滑条的那个事件里值会变，警告突然出现会让 GUI 报错。
        /// Returns the warning to show when the values of this Physics Config are too large for the neighbor limit of GPU mode (<see cref="SphGpuSolver.MaxNeighbors"/>), or null. CPU mode has no limit and also gives null.
        /// Get it before drawing the fields and show it after them: values change during the event that drags a slider, and a warning that appears halfway makes the GUI throw.
        /// この Physics Config の値が GPU モードの近傍上限（<see cref="SphGpuSolver.MaxNeighbors"/>）に対して大きすぎる場合に警告文を、そうでなければ null を返す。CPU モードには上限がないため null を返す。
        /// フィールドの描画前に取得し、描画後に表示すること：スライダーをドラッグしたイベントの途中で値が変わり、警告が急に現れると GUI がエラーになる。
        /// </summary>
        /// <param name="config"><see cref="Liquid2DPhysicsConfig"/> 的序列化对象。 // Serialized object of a <see cref="Liquid2DPhysicsConfig"/>. // <see cref="Liquid2DPhysicsConfig"/> のシリアライズオブジェクト。</param>
        public static string NeighborLimitWarning(SerializedObject config)
        {
            if (config.FindProperty("mode").intValue != (int)Liquid2DSimulationMode.Gpu) return null;

            // 材质的倍率要有液体登记过才知道（Play 或预览中），平时按 1 算。 // Material scales are known only once liquids are registered (in Play mode or the preview); otherwise 1 is assumed. // マテリアルの倍率は液体が登録されて初めて分かる（Play またはプレビュー中）。それ以外は 1 とみなす。
            float scale = 0f;
            if (Liquid2DSimulation.HasInstance)
                foreach (var d in Liquid2DSimulation.Instance.Descriptors) scale = Mathf.Max(scale, d && d.Material != null ? d.Material.TargetDensityScale : 1f);
            if (scale <= 0f) scale = 1f;

            float rest = SphGpuSolver.RestNeighbors(config.FindProperty("smoothingRadius").floatValue, config.FindProperty("targetDensity").floatValue * scale);
            if (rest * 4f <= SphGpuSolver.MaxNeighbors) return null;
            return L(
                $"Smoothing Radius 和 Target Density 太大：静止时一个粒子约有 {rest:F0} 个邻居，受挤压时会到约 3 倍，离 GPU 模式的上限 {SphGpuSolver.MaxNeighbors} 个太近，或已经超过。液体深或冲击大时可能炸开，也很慢。请调小其中一个，或改用 CPU 模式（没有上限，但更慢）。",
                $"Smoothing Radius and Target Density are too large: a particle has about {rest:F0} neighbors at rest and about 3 times as many when compressed, which is over or too close to the {SphGpuSolver.MaxNeighbors} that GPU mode counts at most. Deep liquid or hard impacts may make it blow up, and it is slow. Lower one of them, or use CPU mode (no limit, but slower).",
                $"Smoothing Radius と Target Density が大きすぎます。1 粒子の近傍は静止時で約 {rest:F0} 個、圧縮されると約 3 倍になり、GPU モードの上限 {SphGpuSolver.MaxNeighbors} 個に近すぎるか、超えています。液体が深い場合や強い衝撃があると弾け飛ぶことがあり、処理も重くなります。どちらかを下げるか、CPU モード（上限なし、ただしより遅い）を使ってください。");
        }
    }
}

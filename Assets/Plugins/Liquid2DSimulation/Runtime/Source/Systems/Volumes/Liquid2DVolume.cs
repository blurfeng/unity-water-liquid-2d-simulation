using System;
using System.Collections.Generic;
using System.ComponentModel;
using UnityEngine.Rendering;
using Fs.Liquid2D.Localization;

namespace Fs.Liquid2D.Volumes
{
    [DisplayName("Liquid2D")]
    public class Liquid2DVolume : VolumeComponent
    {
        [LocalizationTooltip("是否启用2D流体 Renderer Feature 配置重载。",
             "Whether to enable 2D fluid Renderer Feature configuration override.",
             "2D流体レンダラーフィーチャー設定の上書きを有効にするかどうか。")]
        public BoolParameter IsActive = new BoolParameter(true, true);
        
        /// <summary>
        /// 2D流体 Volume 数据列表。
        /// 因为 Volume 不支持添加相同类型的组件，所以这里使用列表来支持多组配置。
        /// 每个 Liquid2DVolumeData 对应一个 Renderer Feature 的配置。使用 nameTag 来区分不同的配置。
        /// 
        /// 2D fluid Volume data list.
        /// Since Volume doesn't support adding components of the same type, we use a list here to support multiple configurations.
        /// Each Liquid2DVolumeData corresponds to a Renderer Feature configuration. Use nameTag to distinguish different configurations.
        /// 
        /// 2D流体Volumeデータリスト。
        /// Volumeは同じタイプのコンポーネントの追加をサポートしていないため、ここではリストを使用して複数の設定をサポートします。
        /// 各Liquid2DVolumeDataはRenderer Featureの設定に対応します。nameTagを使用して異なる設定を区別します。
        /// </summary>
        public Liquid2DVolumeDataListParameter Liquid2DVolumeDataList = new Liquid2DVolumeDataListParameter(
            new List<Liquid2DVolumeData>
            {
                new Liquid2DVolumeData("Liquid2D"),
            }, true);
        
        /// <summary>
        /// 多个 Volume 叠加时，列表按 NameTag 合并而不是整个替换，这样每个 Volume 可以只管自己的液体；Is Active 关掉的组件，它的条目不参与合并。
        /// When Volumes stack up, the list is merged by NameTag instead of being replaced, so each Volume can handle its own liquid only; the entries of a component whose Is Active is off are left out.
        /// 複数の Volume が重なるとき、リストは丸ごと置き換えずに NameTag ごとにマージするため、各 Volume は自分の液体だけを設定できます。Is Active がオフのコンポーネントの項目は対象外です。
        /// </summary>
        public override void Override(VolumeComponent state, float interpFactor)
        {
            if (interpFactor <= 0f) return;

            var target = (Liquid2DVolume)state;
            if (IsActive.overrideState)
            {
                target.IsActive.Override(IsActive.value);
                if (!IsActive.value) return;
            }
            if (Liquid2DVolumeDataList.overrideState) target.Liquid2DVolumeDataList.Merge(Liquid2DVolumeDataList.value);
        }

        /// <summary>
        /// 取 Feature 当前生效的设置：Volume 里有同标签的启用条目就用条目，否则用 Feature 自己的；条目的渲染层掩码为 Nothing 时沿用 Feature 的掩码。
        /// Resolve the settings in effect for a Feature: the active entry with the same tag if the Volumes have one, otherwise the Feature's own; a rendering layer mask set to Nothing in the entry falls back to the Feature's mask.
        /// Feature に適用する設定を求める：Volume に同じタグの有効な項目があればそれを、なければ Feature 自身の設定を使う。項目のレンダリングレイヤーマスクが Nothing の場合は Feature のマスクを使う。
        /// </summary>
        internal static void ResolveSettings(Liquid2DRenderFeatureSettings result, Liquid2DRenderFeatureSettings feature)
        {
            var volume = VolumeManager.instance.stack.GetComponent<Liquid2DVolume>();
            Liquid2DVolumeData data = null;
            bool active = volume && volume.IsActive.value && volume.Liquid2DVolumeDataList.overrideState &&
                          volume.GetData(feature.NameTag, out data) && data.IsActive;
            // CopyFrom 拷进既有实例，没有每帧分配。 // CopyFrom writes into the existing instance, no per-frame allocation. // CopyFrom は既存インスタンスへ書き込み、毎フレームの割り当て無し。
            result.CopyFrom(active ? data : feature);
            if (!active) return;
            if ((uint)result.ObstructorRenderingLayerMask == 0) result.ObstructorRenderingLayerMask = feature.ObstructorRenderingLayerMask;
            if ((uint)result.OccluderRenderingLayerMask == 0) result.OccluderRenderingLayerMask = feature.OccluderRenderingLayerMask;
        }

        /// <summary>
        /// 根据名称标签获取对应的 Liquid2DVolumeData。
        /// Get corresponding Liquid2DVolumeData based on name tag.
        /// 名前タグに基づいて対応するLiquid2DVolumeDataを取得。
        /// </summary>
        /// <param name="nameTag"></param>
        /// <param name="data"></param>
        /// <returns></returns>
        public bool GetData(string nameTag, out Liquid2DVolumeData data)
        {
            data = null;
            
            var list = Liquid2DVolumeDataList.value;
            if ( list is { Count: > 0 })
            {
                foreach (var item in list)
                {
                    if (item.NameTag == nameTag)
                    {
                        data = item;
                        return true;
                    }
                }
            }

            // 走到这里必然未匹配（匹配时已在循环内 return true），data 仍为 null。 // Reaching here means no match (a match returns true above); data is still null. // 未一致のみここに到達。
            return false;
        }
    }

    /// <summary>
    /// 2D流体 Volume 数据。
    /// 允许在运行时通过 Volume 系统重载 Liquid2DRenderFeatureSettings 的配置。
    /// </summary>
    [Serializable]
    public class Liquid2DVolumeData : Liquid2DRenderFeatureSettings
    {
        public Liquid2DVolumeData(string nameTag)
        {
            this.NameTag = nameTag;
        }
        
        [LocalizationTooltip("是否启用该配置。",
             "Whether to enable this configuration.",
             "この設定を有効にするかどうか。")]
        public bool IsActive;
    }
}
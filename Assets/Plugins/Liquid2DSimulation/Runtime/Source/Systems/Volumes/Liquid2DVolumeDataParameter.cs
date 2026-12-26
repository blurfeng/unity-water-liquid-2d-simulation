using System;
using System.Collections.Generic;
using UnityEngine.Rendering;

namespace Fs.Liquid2D.Volumes
{
    /// <summary>
    /// 2D流体 Volume 数据列表参数。
    /// 用于在 Volume 组件中支持多组 Liquid2DVolumeData 配置。
    /// 
    /// 2D fluid Volume data list parameter.
    /// Used to support multiple Liquid2DVolumeData configurations in Volume components.
    /// 
    /// 2D流体Volumeデータリストパラメータ。
    /// VolumeコンポーネントでLiquid2DVolumeDataの複数設定をサポートするために使用。
    /// </summary>
    [Serializable]
    public class Liquid2DVolumeDataListParameter : VolumeParameter<List<Liquid2DVolumeData>>
    {
        public Liquid2DVolumeDataListParameter(List<Liquid2DVolumeData> value, bool overrideState = false)
            : base(value, overrideState) { }

        // Volume 栈上累积合并结果的列表（条目是引用，不拷贝）；栈每次更新会先把 value 换回默认值，据此判断是不是新一轮。
        // The list on the Volume stack that accumulates the merge (entries are references, not copies). Each stack update first resets value to the default, which tells a new round.
        // Volume スタック上でマージ結果を蓄積するリスト（要素は参照）。スタック更新時に value が既定値へ戻るため、それで新しい回を判定。
        [NonSerialized] private List<Liquid2DVolumeData> _merged;

        /// <summary>
        /// 把一个 Volume 的条目按 NameTag 并进来：同标签的替换，其余保留；没启用的条目不参与，同一列表里标签重复时取第一条启用的。
        /// Merge one Volume's entries by NameTag: same tag replaces, others are kept. Entries that are off take no part; with duplicate tags in one list the first active one wins.
        /// 1 つの Volume の項目を NameTag ごとにマージ：同じタグは置き換え、他は保持。無効な項目は対象外、同一リスト内でタグが重複する場合は最初の有効な項目を採用。
        /// </summary>
        internal void Merge(List<Liquid2DVolumeData> source)
        {
            _merged ??= new List<Liquid2DVolumeData>();
            if (!ReferenceEquals(m_Value, _merged))
            {
                _merged.Clear();
                m_Value = _merged;
            }
            overrideState = true;
            if (source == null) return;

            for (int i = source.Count - 1; i >= 0; i--)
            {
                var entry = source[i];
                if (entry is not { IsActive: true }) continue;

                int same = 0;
                while (same < _merged.Count && _merged[same].NameTag != entry.NameTag) same++;
                if (same < _merged.Count) _merged[same] = entry;
                else _merged.Add(entry);
            }
        }
    }
}
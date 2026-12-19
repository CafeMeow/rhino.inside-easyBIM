namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>
    /// EasyBIM 图层。LayerId 是稳定键，Name 只用于显示。
    /// </summary>
    public sealed class EasyBimLayer
    {
        public EasyBimLayer(int layerId, string name, string discipline)
        {
            LayerId = layerId;
            Name = name ?? string.Empty;
            Discipline = discipline ?? string.Empty;
        }

        /// <summary>GuiDB.Layer 的整数 Id，跨命令稳定。</summary>
        public int LayerId { get; }

        /// <summary>图层名（显示值，可能重名）。</summary>
        public string Name { get; }

        /// <summary>
        /// 专业名。
        /// [待确认] easybim-api 公开能力清单只确认了图层读取（EBC.DOC.LAYER_LIST），
        /// 未给出“专业”字段；当前由适配器在可得时填充，否则为空字符串。
        /// </summary>
        public string Discipline { get; }

        public override string ToString()
        {
            return string.IsNullOrEmpty(Discipline)
                ? Name + " (" + LayerId + ")"
                : Discipline + "/" + Name + " (" + LayerId + ")";
        }
    }
}

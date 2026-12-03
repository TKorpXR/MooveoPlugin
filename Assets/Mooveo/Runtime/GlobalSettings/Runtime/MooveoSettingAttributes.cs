using System;

namespace GlobalSettings.Core
{
    /// <summary>
    /// Présentation d'un réglage dans l'application Mooveo. Facultatif : tout champ enregistré par Unity dans
    /// GlobalSettings (ou une classe qui en dérive) y apparaît déjà, avec le titre de son <c>[Header]</c>, l'aide de
    /// son <c>[Tooltip]</c> et les bornes de son <c>[Range]</c>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class MooveoSettingAttribute : Attribute
    {
        public string Label;
        public string Help;
        /// <summary>Bornes et pas d'un nombre ; <see cref="double.NaN"/> = aucune.</summary>
        public double Min = double.NaN, Max = double.NaN, Step = double.NaN;
        public string Unit;
        /// <summary>Montré dans Mooveo sans pouvoir être modifié (valeur détectée par le jeu…).</summary>
        public bool ReadOnly;

        public MooveoSettingAttribute() { }
        public MooveoSettingAttribute(string label) => Label = label;
    }

    /// <summary>Réglage que Mooveo ne montre pas.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class MooveoHiddenAttribute : Attribute { }
}

using GBFRDamageControl.Template.Configuration;

using Reloaded.Mod.Interfaces.Structs;

using System.ComponentModel;

namespace GBFRDamageControl
{
    public class Config : Configurable<Config>
    {
        [DisplayName("Disable Damage Variance/Randomization")]
        [Description("""
            Whether to disable damage variance by canceling the final randomization. 
            By game default, the game applies 5% random variance (95%<->105%) to the final attack/damage value.
            Checked = damage no longer slightly randomized. Unchecked = vanilla behavior.
            """)]
        [DefaultValue(true)]
        public bool DisableDamageVariance { get; set; } = true;

        [DisplayName("Disable Main Buff/Debuff/Weakpoint/Random Variance Attack Function")]
        [Description("""
            Disables the function handling buff/debuff/weakpoint/random variance (and possibly more) to the attack.
            You should leave this unchecked.
            """)]
        [DefaultValue(false)]
        public bool DisableMainBuffDebuffWeakpointRandomVarianceFunction { get; set; } = false;
    }

    /// <summary>
    /// Allows you to override certain aspects of the configuration creation process (e.g. create multiple configurations).
    /// Override elements in <see cref="ConfiguratorMixinBase"/> for finer control.
    /// </summary>
    public class ConfiguratorMixin : ConfiguratorMixinBase
    {
        // 
    }
}

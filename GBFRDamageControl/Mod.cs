using GBFRDamageControl.Template;

using Reloaded.Mod.Interfaces;
using Reloaded.Memory.Interfaces;

using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.Enums;
using Reloaded.Memory.SigScan.ReloadedII.Interfaces;
using System.Diagnostics;


#if DEBUG
using System.Diagnostics;
#endif

namespace GBFRDamageControl;

/// <summary>
/// Your mod logic goes here.
/// </summary>
public class Mod : ModBase // <= Do not Remove.
{
    /// <summary>
    /// Provides access to the mod loader API.
    /// </summary>
    private readonly IModLoader _modLoader;

    /// <summary>
    /// Provides access to the Reloaded.Hooks API.
    /// </summary>
    /// <remarks>This is null if you remove dependency on Reloaded.SharedLib.Hooks in your mod.</remarks>
    private readonly IReloadedHooks? _hooks;

    /// <summary>
    /// Provides access to the Reloaded logger.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Entry point into the mod, instance that created this class.
    /// </summary>
    private readonly IMod _owner;

    /// <summary>
    /// Provides access to this mod's configuration.
    /// </summary>
    private Config _configuration;

    /// <summary>
    /// The configuration of the currently executing mod.
    /// </summary>
    private readonly IModConfig _modConfig;

    private nint _ogVarianceAssignInstAddr;
    private byte[] _ogVarianceAssignBytes;

    public delegate void ExEmDamage_ApplyBuffDebuffs_WeakPoint_VarianceFunction(nint @this, nint attackPtr);
    public IHook<ExEmDamage_ApplyBuffDebuffs_WeakPoint_VarianceFunction> HOOK_VarianceApplyFunction;

    public Mod(ModContext context)
    {
        _modLoader = context.ModLoader;
        _hooks = context.Hooks;
        _logger = context.Logger;
        _owner = context.Owner;
        _configuration = context.Configuration;
        _modConfig = context.ModConfig;

#if DEBUG
        // Attaches debugger in debug mode; ignored in release.
        Debugger.Launch();
#endif

        // For more information about this template, please see
        // https://reloaded-project.github.io/Reloaded-II/ModTemplate/

        // If you want to implement e.g. unload support in your mod,
        // and some other neat features, override the methods in ModBase.

        /*.text:00007FF7E67FE639                 mov     ecx, cs:dword_7FF7EC6CA6D8
          .text:00007FF7E67FE63F                 imul    edx, ecx, 19660Dh
          .text:00007FF7E67FE645                 add     edx, 0.014584391
          .text:00007FF7E67FE64B                 mov     eax, ecx
          .text:00007FF7E67FE64D                 lock cmpxchg cs:dword_7FF7EC6CA6D8, edx
      --> .text:00007FF7E67FE655                 vmulss  xmm1, xmm0, cs:g_0_05  <--- We want to neutralize this instruction
          .text:00007FF7E67FE65D                 jz      short loc_7FF7E67FE678
          .text:00007FF7E67FE65F                 nop
          .text:00007FF7E67FE660
          .text:00007FF7E67FE660 loc_7FF7E67FE660:                       ; CODE XREF: ExEmDamage__ApplyDamageVariance+D6↓j
          .text:00007FF7E67FE660                 mov     ecx, eax
          .text:00007FF7E67FE662                 imul    edx, eax, 19660Dh
          .text:00007FF7E67FE668                 add     edx, 3C6EF35Fh
          .text:00007FF7E67FE66E                 lock cmpxchg cs:dword_7FF7EC6CA6D8, edx
          .text:00007FF7E67FE676                 jnz     short loc_7FF7E67FE660
          .text:00007FF7E67FE678
          .text:00007FF7E67FE678 loc_7FF7E67FE678:                       ; CODE XREF: ExEmDamage__ApplyDamageVariance+BD↑j
          .text:00007FF7E67FE678                 shr     ecx, 8
          .text:00007FF7E67FE67B                 vcvtsi2ss xmm2, xmm2, ecx
          .text:00007FF7E67FE67F                 vmulss  xmm2, xmm2, cs:dword_7FF7EA5D7284
          .text:00007FF7E67FE687                 vaddss  xmm2, xmm2, cs:flt_7FF7E9AE40AC
          .text:00007FF7E67FE68F                 vmulss  xmm1, xmm1, xmm2
          .text:00007FF7E67FE693                 vaddss  xmm0, xmm1, xmm0
          .text:00007FF7E67FE697                 vxorps  xmm1, xmm1, xmm1
          .text:00007FF7E67FE69B                 vmaxss  xmm0, xmm1, xmm0
          .text:00007FF7E67FE69F                 vmovss  xmm1, cs:dword_7FF7E9AE40C4
          .text:00007FF7E67FE6A7                 vminss  xmm0, xmm1, xmm0
          .text:00007FF7E67FE6AB                 vcvttss2si eax, xmm0
          .text:00007FF7E67FE6AF                 mov     [rsi+0D0h], eax    <--- rdi/rsi+0xD0 = Damage.
        */

        WeakReference<IStartupScanner> startupScanner = _modLoader.GetController<IStartupScanner>();
        if (!startupScanner.TryGetTarget(out IStartupScanner? target))
        {
            _logger.WriteLine($"[{_modConfig.ModId}] Unable to get IStartupScanner?");
            return;
        }

        var imageBase = Process.GetCurrentProcess().MainModule.BaseAddress;

        target.AddMainModuleScan("89 86 ?? ?? ?? ?? C5 F8 28 74 24 ?? 48 83 C4 ?? 5B 5F 5E C3 CC CC CC CC CC CC", (result) =>
        {
            var addr = imageBase + result.Offset;

            _ogVarianceAssignInstAddr = addr;
            nuint uaddr = (nuint)_ogVarianceAssignInstAddr;

            _ogVarianceAssignBytes = new byte[6];
            Reloaded.Memory.Memory.Instance.SafeRead(uaddr, _ogVarianceAssignBytes);

            ApplyVarianceInstructionPatchFromConfig();
        });

        target.AddMainModuleScan("56 57 53 48 83 EC ?? C5 F8 29 74 24 ?? 48 85 D2 0F 84 ?? ?? ?? ?? 48 89 D6", (result) =>
        {
            var addr = imageBase + result.Offset;

            HOOK_VarianceApplyFunction = _hooks!.CreateHook<ExEmDamage_ApplyBuffDebuffs_WeakPoint_VarianceFunction>(ApplyBuffDebuffs_WeakPoint_VarianceFunction, addr).Activate();
            ApplyVarianceFunctionHookFromConfig();
        });
    }

    private void /*ExEmDamage::*/ApplyBuffDebuffs_WeakPoint_VarianceFunction(nint @this, nint attackPtr)
    {
        if (_configuration.DisableMainBuffDebuffWeakpointRandomVarianceFunction)
            return;

        HOOK_VarianceApplyFunction.OriginalFunction(@this, attackPtr);
    }

    private void WriteBytes(ref nuint currentAddress, Span<byte> bytes)
    {
        Reloaded.Memory.Memory.Instance.SafeWrite(currentAddress, bytes);
        currentAddress += (uint)bytes.Length;
    }

    #region Standard Overrides
    public override void ConfigurationUpdated(Config configuration)
    {
        // Apply settings from configuration.
        // ... your code here.
        _configuration = configuration;
        _logger.WriteLine($"[{_modConfig.ModId}] Config Updated: Applying");

        ApplyVarianceInstructionPatchFromConfig();
        ApplyVarianceFunctionHookFromConfig();
    }

    private void ApplyVarianceFunctionHookFromConfig()
    {
        if (!_configuration.DisableMainBuffDebuffWeakpointRandomVarianceFunction && HOOK_VarianceApplyFunction.IsHookEnabled)
        {
            HOOK_VarianceApplyFunction.Disable();
            _logger.WriteLine($"[{_modConfig.ModId}] Restored main damage buff/debuff/weakpoint/rand variance attack function (vanilla).", System.Drawing.Color.LimeGreen);
        }
        else if (_configuration.DisableMainBuffDebuffWeakpointRandomVarianceFunction && !HOOK_VarianceApplyFunction.IsHookEnabled)
        {
            HOOK_VarianceApplyFunction.Enable();
            _logger.WriteLine($"[{_modConfig.ModId}] Disabled main damage buff/debuff/weakpoint/rand variance attack function function.", System.Drawing.Color.LimeGreen);
        }
    }

    private void ApplyVarianceInstructionPatchFromConfig()
    {
        if (!_configuration.DisableDamageVariance)
        {
            Reloaded.Memory.Memory.Instance.SafeWrite((nuint)_ogVarianceAssignInstAddr, _ogVarianceAssignBytes);
            _logger.WriteLine($"[{_modConfig.ModId}] Restored damage variance randomization (vanilla).", System.Drawing.Color.LimeGreen);
        }
        else
        {
            Reloaded.Memory.Memory.Instance.SafeWrite((nuint)_ogVarianceAssignInstAddr, 
            [
                0xf3, 0x0f, 0x10, 0xc8, /*  vmulss  xmm1, xmm0, cs:g_0_05 -----> movss  xmm1, xmm0 */
                0x90, 0x90, 0x90, 0x90, /* nops */ 
             ]);
            _logger.WriteLine($"[{_modConfig.ModId}] Disabled damage variance randomization.", System.Drawing.Color.LimeGreen);
        }
    }
    #endregion

    #region For Exports, Serialization etc.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
    public Mod() { }
#pragma warning restore CS8618
    #endregion
}
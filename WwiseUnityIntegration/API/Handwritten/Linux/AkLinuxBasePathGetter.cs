#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
public partial class AkBasePathGetter
{
	// Wwise API Change: Rescored soundbanks are identical between platforms.
	// This probably does nothing because Wwise doesn't seem to look here other than for platform settings which are defaulted to global anyway.
	// was "Linux"
	static string DefaultPlatformName = "Windows"; 
}
#endif
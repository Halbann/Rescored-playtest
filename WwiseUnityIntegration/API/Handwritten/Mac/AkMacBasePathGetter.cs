#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
public partial class AkBasePathGetter
{
	// Wwise API Change: Rescored soundbanks are identical between platforms.
	// This probably does nothing because Wwise doesn't seem to look here other than for platform settings which are defaulted to global anyway.
	// was "Mac"
	static string DefaultPlatformName = "Windows";
}
#endif
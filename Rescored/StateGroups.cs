namespace Rescored
{
    // As in Wwise, state groups always have a default value of None.

    public enum OrbitSafety
    {
        None,
        Safe,
        Unsafe
    }

    public enum SoiState
    {
        None,
        DeepSpace,
        Laythe,
        Mun,
    }

    public enum FlightState
    {
        None,
        Atmosphere,
        Ground,
        Space
    }

    public enum AtmoState
    {
        None,
        Stable,
        Descent,
    }

    public enum HasNode
    {
        None,
        True,
        False,
    }

    public enum NearNode
    {
        None,
        True,
        False,
    }
}

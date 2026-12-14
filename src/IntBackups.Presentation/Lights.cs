using IntBackups.Domain;

namespace IntBackups.Presentation;

/// <summary>RF-011, RF-012: how each traffic light looks on screen and in the tray.</summary>
public static class Lights
{
    public static string Color(TrafficLight light) => light switch
    {
        TrafficLight.Green => "#2E7D32",
        TrafficLight.Yellow => "#F9A825",
        TrafficLight.Red => "#C62828",
        _ => "#9E9E9E",
    };

    public static string TrayIconKey(TrafficLight light) => light switch
    {
        TrafficLight.Green => "tray-green",
        TrafficLight.Yellow => "tray-yellow",
        TrafficLight.Red => "tray-red",
        _ => "tray-none",
    };
}

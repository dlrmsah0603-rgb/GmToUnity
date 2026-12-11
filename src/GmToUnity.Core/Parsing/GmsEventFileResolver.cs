using GmToUnity.Core.Models.Gms;

namespace GmToUnity.Core.Parsing;

/// <summary>
/// Resolves GMS2 object event metadata to its .gml filename and human-readable display name.
/// </summary>
public static class GmsEventFileResolver
{
    public static (string FileName, string DisplayName) Resolve(GmsObjectEvent ev)
    {
        return ev.EventType switch
        {
            0 => ($"Create_{ev.EventNum}.gml", ev.EventNum == 0 ? "Create" : $"Create ({ev.EventNum})"),
            1 => ($"Destroy_{ev.EventNum}.gml", ev.EventNum == 0 ? "Destroy" : $"Destroy ({ev.EventNum})"),
            2 => ($"Alarm_{ev.EventNum}.gml", $"Alarm {ev.EventNum}"),
            3 => ev.EventNum switch
            {
                0 => ("Step_0.gml", "Step"),
                1 => ("Step_1.gml", "Begin Step"),
                2 => ("Step_2.gml", "End Step"),
                _ => ($"Step_{ev.EventNum}.gml", $"Step ({ev.EventNum})")
            },
            4 => ResolveCollision(ev),
            5 => ($"Keyboard_{ev.EventNum}.gml", $"Keyboard ({ev.EventNum})"),
            6 => ($"Mouse_{ev.EventNum}.gml", $"Mouse ({ev.EventNum})"),
            7 => ($"Other_{ev.EventNum}.gml", ResolveOtherDisplayName(ev.EventNum)),
            8 => ($"Draw_{ev.EventNum}.gml", ResolveDrawDisplayName(ev.EventNum)),
            9 => ($"KeyPress_{ev.EventNum}.gml", $"Key Press ({ev.EventNum})"),
            10 => ($"KeyRelease_{ev.EventNum}.gml", $"Key Release ({ev.EventNum})"),
            12 => ($"CleanUp_{ev.EventNum}.gml", "Clean Up"),
            13 => ($"Gesture_{ev.EventNum}.gml", $"Gesture ({ev.EventNum})"),
            _ => ($"Event_{ev.EventType}_{ev.EventNum}.gml", $"Event {ev.EventType}:{ev.EventNum}")
        };
    }

    private static (string FileName, string DisplayName) ResolveCollision(GmsObjectEvent ev)
    {
        var targetName = ev.CollisionObjectId?.Name;
        if (!string.IsNullOrWhiteSpace(targetName))
        {
            return ($"Collision_{targetName}.gml", $"Collision ({targetName})");
        }

        return ($"Collision_{ev.EventNum}.gml", $"Collision ({ev.EventNum})");
    }

    private static string ResolveOtherDisplayName(int eventNum) => eventNum switch
    {
        0 => "Outside Room",
        1 => "Intersect Boundary",
        2 => "Game Start",
        3 => "Game End",
        4 => "Room Start",
        5 => "Room End",
        6 => "No More Lives",
        7 => "Animation End",
        8 => "End of Path",
        9 => "No More Health",
        >= 10 and <= 25 => $"User Event {eventNum - 10}",
        _ => $"Other ({eventNum})"
    };

    private static string ResolveDrawDisplayName(int eventNum) => eventNum switch
    {
        0 => "Draw",
        64 => "Draw GUI",
        72 => "Draw Begin",
        73 => "Draw End",
        74 => "Draw GUI Begin",
        75 => "Draw GUI End",
        76 => "Pre-Draw",
        77 => "Post-Draw",
        _ => $"Draw ({eventNum})"
    };
}

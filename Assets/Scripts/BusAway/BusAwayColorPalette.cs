using UnityEngine;

namespace BusAway
{

public static class BusAwayColorPalette
{
    public static Color Resolve(GameColors color)
    {
        return color switch
        {
            GameColors.BLUE => new Color(0.24f, 0.55f, 1f),
            GameColors.GREEN => new Color(0.27f, 0.76f, 0.27f),
            GameColors.LILAC => new Color(0.73f, 0.59f, 0.91f),
            GameColors.LIGHT_GREEN => new Color(0.54f, 0.93f, 0.54f),
            GameColors.ORANGE => new Color(1f, 0.59f, 0.16f),
            GameColors.PINK => new Color(1f, 0.43f, 0.78f),
            GameColors.PURPLE => new Color(0.53f, 0.37f, 0.92f),
            GameColors.RED => new Color(0.95f, 0.25f, 0.25f),
            GameColors.WHITE => new Color(0.92f, 0.92f, 0.92f),
            GameColors.YELLOW => new Color(0.98f, 0.85f, 0.2f),
            _ => new Color(0.35f, 0.35f, 0.35f)
        };
    }
}
}
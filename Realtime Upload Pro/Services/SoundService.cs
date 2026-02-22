using System;
using System.Media;

namespace Realtime_Upload_Pro.Services;

public static class SoundService
{
    public static void PlaySuccess()
    {
        try
        {
            // Windows success sound
            SystemSounds.Asterisk.Play();
        }
        catch { }
    }

    public static void PlayError()
    {
        try
        {
            // Windows error sound
            SystemSounds.Hand.Play();
        }
        catch { }
    }

    public static void PlayNotification()
    {
        try
        {
            // Windows notification sound
            SystemSounds.Exclamation.Play();
        }
        catch { }
    }
}

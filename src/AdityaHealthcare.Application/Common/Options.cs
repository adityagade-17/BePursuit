using System.ComponentModel.DataAnnotations;

namespace AdityaHealthcare.Application.Common;

public class BookingOptions
{
    /// <summary>IANA time zone used when staff enter slot times.</summary>
    [Required] public string TimeZone { get; set; } = "Asia/Kolkata";

    /// <summary>A slot stops being bookable this many minutes before it starts.</summary>
    [Range(0, 10_080)] public int MinimumNoticeMinutes { get; set; } = 120;

    /// <summary>Patients can cancel or move a booking until this many hours before it starts.</summary>
    [Range(0, 720)] public int ChangeCutoffHours { get; set; } = 4;

    /// <summary>An unpaid online booking gives its slot back after this many minutes.</summary>
    [Range(5, 1440)] public int PaymentWindowMinutes { get; set; } = 15;
}

/// <summary>Business details shown on the website. Empty values are hidden.</summary>
public class SiteOptions
{
    [Required] public string Name { get; set; } = "Aditya Healthcare";

    /// <summary>Public address without a trailing slash. Used in emails, the sitemap and canonical links.</summary>
    [Required, Url] public string BaseUrl { get; set; } = "https://localhost:7180";
    public string Phone { get; set; } = "";
    public string WhatsApp { get; set; } = "";
    public string Email { get; set; } = "";
    public string Address { get; set; } = "";
    public string Areas { get; set; } = "";
}

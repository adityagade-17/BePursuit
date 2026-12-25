namespace AdityaHealthcare.Application.Common;

public static class Patterns
{
    public const string Phone = @"^\+?[0-9][0-9 \-]{8,16}[0-9]$";
    public const string PhoneMessage = "Enter a valid phone number.";

    public const string Password = @"^(?=.*[A-Za-z])(?=.*\d).{10,100}$";
    public const string PasswordMessage = "Use 10 or more characters with at least one letter and one number.";

    public const string Slug = "^[a-z0-9]+(-[a-z0-9]+)*$";
    public const string SlugMessage = "Use lower-case letters, numbers and single hyphens.";

    public const string Icon = "^[a-z0-9]+(-[a-z0-9]+)*$";
}

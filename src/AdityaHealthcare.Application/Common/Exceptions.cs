namespace AdityaHealthcare.Application.Common;

/// <summary>Base for errors whose message is safe to show to the caller.</summary>
public abstract class AppException(string message) : Exception(message);

public class NotFoundException(string what) : AppException($"{what} was not found.");

public class ConflictException(string message) : AppException(message);

public class InvalidRequestException(string message) : AppException(message);

public class NotSignedInException(string message) : AppException(message);

public class GatewayException(string message) : AppException(message);

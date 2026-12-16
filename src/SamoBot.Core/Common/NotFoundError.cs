using FluentResults;

namespace SamoBot.Core.Common;

public class NotFoundError(string message) : Error(message);

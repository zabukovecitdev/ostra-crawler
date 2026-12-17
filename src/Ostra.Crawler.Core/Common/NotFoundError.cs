using FluentResults;

namespace Ostra.Crawler.Core.Common;

public class NotFoundError(string message) : Error(message);

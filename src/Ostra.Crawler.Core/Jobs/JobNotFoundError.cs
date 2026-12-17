using Ostra.Crawler.Core.Common;

namespace Ostra.Crawler.Core.Jobs;

public sealed class JobNotFoundError(int id) : NotFoundError($"Job {id} was not found.");

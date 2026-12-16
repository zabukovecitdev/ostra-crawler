using SamoBot.Core.Common;

namespace SamoBot.Core.Jobs;

public sealed class JobNotFoundError(int id) : NotFoundError($"Job {id} was not found.");

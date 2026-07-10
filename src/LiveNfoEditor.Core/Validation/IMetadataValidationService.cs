using LiveNfoEditor.Core.Models;

namespace LiveNfoEditor.Core.Validation;

public interface IMetadataValidationService
{
    IReadOnlyList<ValidationIssue> Validate(ConcertEditSession session);
}

namespace Rawaq.Domain.Operations;

/// <summary>The status of a job. The API and the database write it kebab-case (<c>on-the-way</c>); the front end maps it from <c>on_the_way</c>.</summary>
public enum JobStatus
{
    Planned,
    OnTheWay,
    Done,
    Failed,
}

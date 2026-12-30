namespace Banking.Modules.Operations.Domain;

public static class OperationsErrors
{
    public const string InvalidTaskTransition = "task.invalid_status_transition";
    public const string AssignedToSomeoneElse = "task.assigned_to_someone_else";
    public const string TitleRequired = "task.title_required";
    public const string AssigneeNotInBranch = "task.assignee_not_in_branch";
    public const string InvalidTarget = "target.invalid";
}

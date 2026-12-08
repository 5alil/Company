using BB.Application.Messaging;
using Identity.Application.Abstractions;

namespace Identity.Application.Features.Account.SignIn;

/// <summary>
/// Handles <see cref="SignInCommand"/>: checks the password (with lockout), and records the sign-in. A user who must
/// change their password gets <see cref="SignInStatus.PasswordChangeRequired"/> and no session until they do.
/// Failures, lockouts and the sign-in itself are queued as security events in the same commit.
/// </summary>
public sealed class SignInCommandHandler(CredentialVerifier verifier, IOutbox outbox, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<SignInResult> Handle(SignInCommand command, CancellationToken cancellationToken)
    {
        var check = await verifier.VerifyAsync(command.UserName, command.Password, cancellationToken);
        if (!check.IsValid)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return check.Failure!;
        }

        var user = check.User!;
        if (user.Credential!.MustChangePassword)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return SignInResult.PasswordChangeRequired(user.Id.Value);
        }

        var now = clock.UtcNow;
        user.RecordSuccessfulSignIn(now);
        outbox.EnqueueSignInSucceeded(user, SecurityEventMessages.MethodPassword, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return SignInResult.Succeeded(user.Id.Value);
    }
}

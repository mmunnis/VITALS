/**
 * Why the sign-in page opened, as its `reason` query parameter: the session ended while the user was working (the 401
 * handler), or the user signed out (the shell). The page shows a message for these values only and ignores any other.
 * A signed-out visitor's deep link has no reason, only a return URL.
 */
export const signInReasons = { expired: 'expired', signedOut: 'signed-out' } as const;

export type SignInReason = (typeof signInReasons)[keyof typeof signInReasons];

/**
 * How a Microsoft sign-in ended, as the API says it in the sign-in page's `microsoft` query parameter when it sends the
 * browser back there: cancelled at Microsoft, Microsoft not answering, or refused (no account, deactivated, linked to
 * another Microsoft account, not in an allowed group, too many groups, another organization). Any other value is ignored.
 */
export const microsoftOutcomes = ['cancelled', 'unavailable', 'no-account', 'deactivated', 'elsewhere', 'no-group', 'overage', 'tenant'] as const;

export type MicrosoftOutcome = (typeof microsoftOutcomes)[number];

/** The refusals tied to the Microsoft account: the button then offers a different one (the SSO spec, 3.5 choice 2). */
export const accountRefusals: readonly MicrosoftOutcome[] = ['no-account', 'deactivated', 'elsewhere', 'no-group', 'overage'];

/**
 * Why the sign-in page opened, as its `reason` query parameter: the session ended while the user was working (the 401
 * handler), or the user signed out (the shell). The page shows a message for these values only and ignores any other.
 * A signed-out visitor's deep link has no reason, only a return URL.
 */
export const signInReasons = { expired: 'expired', signedOut: 'signed-out' } as const;

export type SignInReason = (typeof signInReasons)[keyof typeof signInReasons];

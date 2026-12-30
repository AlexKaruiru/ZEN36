package com.zen36.sharedkernel;

/**
 * A module that knows when somebody must not sign in, whatever their account says (ISignInGate in .NET): HR, of who left or is suspended. Asked at every
 * sign-in and each time a session is renewed, so nothing has to be switched off or on again.
 */
public interface SignInGate {

    /** userName in lower case. */
    boolean isClosed(String userName);
}

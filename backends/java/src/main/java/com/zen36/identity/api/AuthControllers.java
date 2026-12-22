package com.zen36.identity.api;

import com.zen36.identity.application.AuthDtos.ChangePasswordRequest;
import com.zen36.identity.application.AuthDtos.LoginRequest;
import com.zen36.identity.application.AuthDtos.MeDto;
import com.zen36.identity.application.AuthDtos.RefreshRequest;
import com.zen36.identity.application.AuthDtos.TokenResponse;
import com.zen36.identity.application.AuthService;
import com.zen36.infrastructure.security.AllowAnonymous;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;

/** Same routes as the .NET AuthController and IamController (me). */
@RestController
@RequestMapping("/api/v1/iam")
public class AuthControllers {

    private final AuthService auth;

    public AuthControllers(AuthService auth) {
        this.auth = auth;
    }

    @AllowAnonymous
    @PostMapping("/auth/login")
    public TokenResponse login(@RequestBody LoginRequest request) { return auth.login(request); }

    @AllowAnonymous
    @PostMapping("/auth/refresh")
    public TokenResponse refresh(@RequestBody RefreshRequest request) { return auth.refresh(request); }

    @AllowAnonymous
    @PostMapping("/auth/logout")
    @ResponseStatus(HttpStatus.NO_CONTENT)
    public void logout(@RequestBody RefreshRequest request) { auth.logout(request); }

    @PostMapping("/auth/change-password")
    @ResponseStatus(HttpStatus.NO_CONTENT)
    public void changePassword(@RequestBody ChangePasswordRequest request) { auth.changePassword(request); }

    @GetMapping("/me")
    public MeDto me() { return auth.me(); }
}

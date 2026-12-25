import { Body, Controller, Get, Post, Req, Res } from '@nestjs/common';
import type { Request, Response } from 'express';
import { AuthService } from './auth.service';
import { clearSessionCookie, sessionCookie } from './session';

@Controller('auth')
export class AuthController {
  constructor(private readonly auth: AuthService) {}

  @Get('check')
  check(@Req() request: Request, @Res() response: Response): void {
    this.auth.check(request.headers.cookie);
    response.setHeader('Cache-Control', 'no-store');
    response.status(204).end();
  }

  @Post('login')
  async login(@Body() body: { code?: unknown; remember?: unknown }, @Res() response: Response): Promise<void> {
    const remember = body?.remember === true;
    const token = await this.auth.login(typeof body?.code === 'string' ? body.code.trim() : '', remember);
    response.setHeader('Cache-Control', 'no-store');
    if (token) {
      const ttlSeconds = remember ? this.auth.sessionRememberTtlSeconds : this.auth.sessionTtlSeconds;
      response.setHeader('Set-Cookie', sessionCookie(token, ttlSeconds, remember));
    }
    response.status(200).json({ ok: true });
  }

  @Post('logout')
  logout(@Res() response: Response): void {
    response.setHeader('Cache-Control', 'no-store');
    response.setHeader('Set-Cookie', clearSessionCookie());
    response.status(204).end();
  }
}

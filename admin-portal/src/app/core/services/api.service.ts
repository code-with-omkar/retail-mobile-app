import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, throwError } from 'rxjs';
import { catchError, tap, timeout } from 'rxjs/operators';
import { ConfigService } from './config.service';
import { ConnectionService, MAINTENANCE_MESSAGE, OFFLINE_MESSAGE, SERVER_MESSAGE, UNAVAILABLE_MESSAGE } from './connection.service';
import { ApiResponse } from '../models/api.model';

/**
 * Centralized API service for all HTTP requests.
 * All feature services should use this for API calls.
 */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private connection = inject(ConnectionService);

  constructor(
    private http: HttpClient,
    private config: ConfigService
  ) {}

  /**
   * Generic GET request.
   */
  get<T>(endpoint: string, options?: { params?: any }): Observable<ApiResponse<T>> {
    let httpParams = new HttpParams();
    if (options?.params) {
      Object.keys(options.params).forEach(key => {
        if (options.params[key] !== null && options.params[key] !== undefined) {
          const value = options.params[key];
          // a list is sent as the parameter repeated: ?status=0&status=1
          if (Array.isArray(value)) for (const one of value) httpParams = httpParams.append(key, one);
          else httpParams = httpParams.set(key, value);
        }
      });
    }

    return this.http.get<ApiResponse<T>>(
      this.config.getUrl(endpoint),
      { params: httpParams }
    ).pipe(
      timeout(this.config.getTimeout()),
      tap(() => this.connection.reached()),
      catchError(error => this.handleError(error))
    );
  }

  /**
   * Generic POST request.
   */
  post<T>(endpoint: string, body: any = null): Observable<ApiResponse<T>> {
    return this.http.post<ApiResponse<T>>(
      this.config.getUrl(endpoint),
      body
    ).pipe(
      timeout(this.config.getTimeout()),
      tap(() => this.connection.reached()),
      catchError(error => this.handleError(error))
    );
  }

  /**
   * Generic PUT request.
   */
  put<T>(endpoint: string, body: any = null): Observable<ApiResponse<T>> {
    return this.http.put<ApiResponse<T>>(
      this.config.getUrl(endpoint),
      body
    ).pipe(
      timeout(this.config.getTimeout()),
      tap(() => this.connection.reached()),
      catchError(error => this.handleError(error))
    );
  }

  /**
   * Generic PATCH request.
   */
  patch<T>(endpoint: string, body: any = null): Observable<ApiResponse<T>> {
    return this.http.patch<ApiResponse<T>>(
      this.config.getUrl(endpoint),
      body
    ).pipe(
      timeout(this.config.getTimeout()),
      tap(() => this.connection.reached()),
      catchError(error => this.handleError(error))
    );
  }

  /**
   * Generic DELETE request.
   */
  delete<T>(endpoint: string): Observable<ApiResponse<T>> {
    return this.http.delete<ApiResponse<T>>(
      this.config.getUrl(endpoint)
    ).pipe(
      timeout(this.config.getTimeout()),
      tap(() => this.connection.reached()),
      catchError(error => this.handleError(error))
    );
  }

  /**
   * Handle API errors consistently.
   */
  private handleError(error: any) {
    let errorMessage = 'An unexpected error occurred';
    const said: string | undefined = error.error?.message;

    if (error.error instanceof ErrorEvent) {
      // Client-side error
      errorMessage = error.error.message;
    } else if (error.status === 0) {
      errorMessage = OFFLINE_MESSAGE;
      this.connection.offline.set(true);
    } else if (error.status === 503 && error.error?.reason === 'Maintenance') {
      errorMessage = said || MAINTENANCE_MESSAGE;
      this.connection.maintenance.set(errorMessage);
    } else if (error.status === 502 || error.status === 503 || error.status === 504) {
      errorMessage = said || UNAVAILABLE_MESSAGE;
    } else if (error.status >= 500) {
      errorMessage = SERVER_MESSAGE;
    } else if (error.status) {
      // The server's own words when it sent any.
      if (said) {
        errorMessage = said;
      } else if (error.error?.errors?.length) {
        errorMessage = error.error.errors.join(', ');
      } else if (error.status === 404) {
        errorMessage = 'Not found. It may have been removed.';
      } else {
        errorMessage = `Error: ${error.status} ${error.statusText}`;
      }
    } else if (error.name === 'TimeoutError') {
      errorMessage = 'The server took too long to respond. Please try again.';
    }

    return throwError(() => ({
      status: error.status,
      message: errorMessage,
      details: error.error,
    }));
  }
}

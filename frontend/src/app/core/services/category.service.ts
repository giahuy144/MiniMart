import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';

@Injectable({ providedIn: 'root' })
export class CategoryService {
  private readonly apiUrl = `${environment.apiUrl}/api/categories`;

  constructor(private http: HttpClient) {}

  getCategories() {
    return this.http.get<any>(this.apiUrl);
  }

  createCategory(data: any) {
    return this.http.post<any>(this.apiUrl, data);
  }
}
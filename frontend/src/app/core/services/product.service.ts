import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment'; // Chỉnh lại nếu đường dẫn khác

@Injectable({
  providedIn: 'root',
})
export class ProductService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = `${environment.apiUrl}/api`;

  // Lấy danh sách danh mục
  getCategories(): Observable<any> {
    return this.http.get<any>(`${this.apiUrl}/categories`);
  }

  // Lấy danh sách sản phẩm
  getProducts(): Observable<any> {
    return this.http.get<any>(`${this.apiUrl}/products?page=1&pageSize=1000`);
  }

  // Thêm mới sản phẩm
  createProduct(payload: any): Observable<any> {
    return this.http.post<any>(`${this.apiUrl}/products`, payload);
  }

  // Cập nhật sản phẩm
  updateProduct(id: number, payload: any): Observable<any> {
    return this.http.put<any>(`${this.apiUrl}/products/${id}`, payload);
  }

  // Xóa sản phẩm
  deleteProduct(id: number): Observable<any> {
    return this.http.delete<any>(`${this.apiUrl}/products/${id}`);
  }
}
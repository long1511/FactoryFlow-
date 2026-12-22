export type Role = 'Admin' | 'Planner' | 'Operator'
export type OrderStatus = 'Draft' | 'Released' | 'InProgress' | 'Completed' | 'Cancelled'

export interface User {
  id: number
  email: string
  fullName: string
  role: Role
}

export interface Material {
  id: number
  code: string
  name: string
  unit: string
  stock: number
  minStock: number
  isLow: boolean
}

export interface Movement {
  id: number
  type: 'Receipt' | 'Consumption' | 'Return' | 'Adjustment'
  quantity: number
  stockAfter: number
  reference: string | null
  note: string | null
  createdAt: string
}

export interface BomLine {
  materialId: number
  materialCode: string
  materialName: string
  unit: string
  quantityPerUnit: number
}

export interface Product {
  id: number
  code: string
  name: string
  bom: BomLine[]
}

export interface Order {
  code: string
  productId: number
  productName: string
  quantity: number
  producedQuantity: number
  scrapQuantity: number
  status: OrderStatus
  dueDate: string
  createdAt: string
  completedAt: string | null
}

export interface Requirement {
  materialCode: string
  materialName: string
  unit: string
  required: number
  inStock: number
  enough: boolean
}

export interface Dashboard {
  ordersByStatus: Record<OrderStatus, number>
  overdueOrders: number
  lowStock: Material[]
  output7Days: { date: string; produced: number; scrap: number }[]
  scrapRate: number
  generatedAt: string
}

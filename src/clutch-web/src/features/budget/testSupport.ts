import type { BudgetCategory, BudgetReview, BudgetTransaction } from '@/lib/api/schemas'

function category(
  id: string,
  parentId: string | null,
  name: string,
  depth: number,
  own: [string, number],
  total: [string, number],
  budget: string | null = null,
): BudgetCategory {
  return { id, parentId, name, depth, ownTotal: own[0], ownCount: own[1], total: total[0], count: total[1], budget }
}

/** Food (own 10.00) > Groceries (own 100.00, budget 200.00) > Produce, a childless Home, and Unallocated. */
export const sampleSummary: BudgetReview = {
  month: '2026-11',
  unallocated: { total: '210.00', count: 4 },
  categories: [
    category('food', null, 'Food', 0, ['10.00', 1], ['135.50', 7]),
    category('groceries', 'food', 'Groceries', 1, ['100.00', 2], ['125.50', 6], '200.00'),
    category('produce', 'groceries', 'Produce', 2, ['25.50', 4], ['25.50', 4]),
    category('home', null, 'Home', 0, ['0.00', 0], ['0.00', 0]),
  ],
}

export function transaction(
  id: string,
  description: string,
  amount: string,
  categoryId: string | null,
  date = '2026-11-14',
  allocation: BudgetTransaction['allocation'] = null,
  confidencePercent: number | null = null,
): BudgetTransaction {
  return {
    id, transactionDate: date, description, amount, accountDescription: 'Everyday', categoryId, allocation, confidencePercent,
    notes: [], noteCoverages: ['Description'],
  }
}

export const sampleTransactions: BudgetTransaction[] = [
  transaction('t1', 'WOOLWORTHS 1234', '56.40', 'groceries'),
  transaction('t2', 'SERVO 4412', '80.00', 'food', '2026-11-12'),
  transaction('t3', 'FARM STAND', '12.50', 'produce', '2026-11-02'),
]

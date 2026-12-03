import { describe, expect, it } from 'vitest'
import { isProjectStatus, statusActions } from './projectStatus'

describe('statusActions', () => {
  it('follows the server-side lifecycle', () => {
    expect(statusActions('Active').map((action) => action.target)).toEqual(['Closed', 'Archived'])
    expect(statusActions('Closed').map((action) => action.target)).toEqual(['Active', 'Archived'])
    expect(statusActions('Archived').map((action) => action.target)).toEqual(['Closed'])
  })
})

describe('isProjectStatus', () => {
  it('accepts only known statuses', () => {
    expect(isProjectStatus('Closed')).toBe(true)
    expect(isProjectStatus('closed')).toBe(false)
    expect(isProjectStatus(null)).toBe(false)
  })
})

import { describe, expect, it } from 'vitest'
import { projectOptions } from './projectOptions'

const acme = { id: 'c1', name: 'Acme' }
const zeta = { id: 'c2', name: 'Żeton' }

describe('projectOptions', () => {
  it('groups projects by client, both sorted by name', () => {
    const options = projectOptions([
      { id: 'p1', name: 'Portal', client: zeta },
      { id: 'p2', name: 'Sklep', client: acme },
      { id: 'p3', name: 'Aplikacja', client: acme },
    ])

    expect(options).toEqual([
      {
        group: 'Acme',
        items: [
          { value: 'p3', label: 'Aplikacja' },
          { value: 'p2', label: 'Sklep' },
        ],
      },
      { group: 'Żeton', items: [{ value: 'p1', label: 'Portal' }] },
    ])
  })

  it("keeps the edited entry's project when it is no longer assignable", () => {
    const options = projectOptions([{ id: 'p1', name: 'Portal', client: acme }], {
      project: { id: 'p9', name: 'Zamknięty' },
      client: zeta,
    })

    expect(options.map((group) => group.group)).toEqual(['Acme', 'Żeton'])
    expect(options[1].items).toEqual([{ value: 'p9', label: 'Zamknięty' }])
  })

  it('does not repeat a project that is still assignable', () => {
    const portal = { id: 'p1', name: 'Portal', client: acme }

    const options = projectOptions([portal], { project: { id: 'p1', name: 'Portal' }, client: acme })

    expect(options).toEqual([{ group: 'Acme', items: [{ value: 'p1', label: 'Portal' }] }])
  })
})

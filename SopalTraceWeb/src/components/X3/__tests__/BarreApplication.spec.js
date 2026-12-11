import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import BarreApplication from '../BarreApplication.vue'

const monter = (props) => mount(BarreApplication, { props, global: { stubs: { RouterLink: true } } })

describe('BarreApplication', () => {
  it.each([
    ['SOPAL\\nada.belguith', 'NB'],
    ['Exemple Operateur', 'EO']
  ])('%s : identité, rôle en dessous et initiales', (identifiant, initiales) => {
    const wrapper = monter({ identifiant, role: 'Opérateur' })
    expect(wrapper.find('[data-test="identite"] strong').text()).toBe(identifiant)
    expect(wrapper.find('[data-test="identite"] span').text()).toBe('Opérateur')
    expect(wrapper.find('.avatar').text()).toBe(initiales)
  })
})

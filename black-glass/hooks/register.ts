import type { EngineInterface, Register, ThemeSetArgs } from 'claude-code'

import { makeColors } from './make-colors.js'

// Made for ClaudeWEBg, which lowers the whole Claude window's opacity over a Wallpaper Engine wallpaper.
// Under a uniform window alpha a, what shows is a * Claude + (1 - a) * wallpaper. A pure black page adds nothing, so the
// wallpaper is only dimmed (no grey haze), and white words keep the largest possible lift over it: a * 255 on every pixel.
// So the surfaces stay at or near black and the words stay white, against the usual advice to tint the grays.
const { theme, problems } = makeColors({
  label: 'Black glass',
  only: 'dark',
  roles: { accent: '#e8875f', danger: '#f06a6a', success: '#5bd08a', warning: '#f0b44a', pro: '#b48cf0' },
  dark: {
    gray: {
      anchors: {
        'surface-0': '#000000',
        'surface-1': '#0a0a0b',
        'surface-2': '#111113',
        'surface-3': '#17171a',
        'text-primary': '#ffffff',
        'text-secondary': '#dcdce0',
        'text-muted': '#b0b0b8',
      },
    },
  },
})

const LOOK: ThemeSetArgs = {
  colors: theme,
  backdrop: { color: '#000000' },
  overrideColorScheme: 'dark',
}

const COMMAND = 'black-glass'

async function apply($: EngineInterface): Promise<string | undefined> {
  const set = await $.theme.set(LOOK)

  return set.isDrawn ? undefined : set.reason
}

export const register: Register = on => {
  on('session.start', async ($, e, next) => {
    const unpainted = problems.find(line => line.startsWith("Desktop won't paint"))

    if (unpainted !== undefined) {
      $.ui.toast(`black-glass: ${unpainted}`)
    }

    // Another theme mod's "off" clears every theme, this one's too: the command puts it back without a reload.
    try {
      await $.command.register({
        name: COMMAND,
        description: 'Apply the black glass theme again. Add "off" to clear it for this session.',
      })
    } catch (error) {
      $.ui.toast(`black-glass: /${COMMAND} is not available (${String(error)})`)
    }

    const unshown = await apply($)

    if (unshown !== undefined) {
      $.ui.status(unshown)
    }

    return next(e)
  })

  on('command.run', { command: COMMAND }, async ($, e) => {
    if (e.args.trim().toLowerCase() === 'off') {
      await $.theme.clear()

      return { text: 'Black glass cleared for this session. /black-glass puts it back; new sessions start with it.' }
    }

    const unshown = await apply($)

    return { text: unshown === undefined ? 'Black glass applied.' : `Black glass set, but not drawn here: ${unshown}` }
  })
}

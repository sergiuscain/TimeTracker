import re

base = open('/workspace/splash/splash-logo1.html').read()

svg_start = '        <svg viewBox="0 0 100 100" fill="none">'
# вырезаем блок svg из base (он там один)
i = base.index('<svg')
j = base.index('</svg>') + len('</svg>')

svgs = {}

svgs[2] = '''<svg viewBox="0 0 100 100" fill="none">
          <defs>
            <linearGradient id="g1" x1="0%" y1="0%" x2="100%" y2="100%">
              <stop offset="0%" style="stop-color:var(--accent)"/>
              <stop offset="100%" style="stop-color:var(--accent2)"/>
            </linearGradient>
          </defs>
          <circle cx="50" cy="50" r="40" stroke="url(#g1)" stroke-width="6"
                  stroke-dasharray="188 251" stroke-linecap="round" transform="rotate(-90 50 50)"/>
          <circle cx="50" cy="50" r="8" fill="url(#g1)"/>
          <path d="M50 50 L50 30" stroke="url(#g1)" stroke-width="4" stroke-linecap="round"/>
        </svg>'''

svgs[3] = '''<svg viewBox="0 0 100 100" fill="none">
          <defs>
            <linearGradient id="g1" x1="0%" y1="0%" x2="100%" y2="100%">
              <stop offset="0%" style="stop-color:var(--accent)"/>
              <stop offset="100%" style="stop-color:var(--accent2)"/>
            </linearGradient>
          </defs>
          <path d="M35 20 L65 20 L65 35 Q65 50 50 50 Q35 50 35 35 Z" stroke="url(#g1)" stroke-width="3" fill="none"/>
          <path d="M35 80 L65 80 L65 65 Q65 50 50 50 Q35 50 35 65 Z" stroke="url(#g1)" stroke-width="3" fill="url(#g1)" opacity="0.25"/>
          <line x1="33" y1="20" x2="67" y2="20" stroke="url(#g1)" stroke-width="4" stroke-linecap="round"/>
          <line x1="33" y1="80" x2="67" y2="80" stroke="url(#g1)" stroke-width="4" stroke-linecap="round"/>
        </svg>'''

svgs[4] = '''<svg viewBox="0 0 100 100" fill="none">
          <defs>
            <linearGradient id="g1" x1="0%" y1="0%" x2="100%" y2="100%">
              <stop offset="0%" style="stop-color:var(--accent)"/>
              <stop offset="100%" style="stop-color:var(--accent2)"/>
            </linearGradient>
          </defs>
          <text x="50" y="50" text-anchor="middle" dominant-baseline="central"
                font-family="Segoe UI, sans-serif" font-size="58" font-weight="800"
                fill="url(#g1)">T</text>
          <path d="M50 10 A40 40 0 0 1 90 50" stroke="url(#g1)" stroke-width="4" stroke-linecap="round" fill="none"/>
        </svg>'''

svgs[5] = '''<svg viewBox="0 0 100 100" fill="none">
          <defs>
            <linearGradient id="g1" x1="0%" y1="0%" x2="100%" y2="100%">
              <stop offset="0%" style="stop-color:var(--accent)"/>
              <stop offset="100%" style="stop-color:var(--accent2)"/>
            </linearGradient>
          </defs>
          <circle cx="50" cy="57" r="34" stroke="url(#g1)" stroke-width="3"/>
          <rect x="44" y="10" width="12" height="9" rx="2.5" fill="url(#g1)"/>
          <line x1="50" y1="57" x2="50" y2="37" stroke="url(#g1)" stroke-width="4" stroke-linecap="round"/>
          <line x1="50" y1="57" x2="63" y2="57" stroke="url(#g1)" stroke-width="3" stroke-linecap="round"/>
          <circle cx="50" cy="57" r="3.5" fill="url(#g1)"/>
        </svg>'''

svgs[6] = '''<svg viewBox="0 0 100 100" fill="none">
          <defs>
            <linearGradient id="g1" x1="0%" y1="0%" x2="100%" y2="100%">
              <stop offset="0%" style="stop-color:var(--accent)"/>
              <stop offset="100%" style="stop-color:var(--accent2)"/>
            </linearGradient>
          </defs>
          <path d="M12 50 Q22 32 32 50 T52 50 T72 50 T92 50" stroke="url(#g1)" stroke-width="4" stroke-linecap="round" fill="none"/>
          <circle cx="52" cy="50" r="7" fill="url(#g1)"/>
          <circle cx="52" cy="50" r="42" stroke="url(#g1)" stroke-width="2" opacity="0.35" stroke-dasharray="6 6" fill="none"/>
        </svg>'''

for n in range(2, 7):
    out = base[:i] + svgs[n] + base[j:]
    open(f'/workspace/splash/splash-logo{n}.html', 'w').write(out)
print("injected")

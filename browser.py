#!/usr/bin/env python3
"""Tiny browser: fetch a URL (or local file), parse a tiny HTML subset, render as text."""
import sys, os, urllib.request, html.parser, textwrap

class MiniHTMLParser(html.parser.HTMLParser):
    def __init__(self):
        super().__init__()
        self.out = []
        self.href = None
        self.in_style = False
        self.in_script = False
        self.list_stack = []
    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag in ('style',): self.in_style=True
        if tag in ('script',): self.in_script=True
        if tag in ('br',): self.out.append('\n')
        if tag in ('p','div','section','article','header','footer','li','tr','h1','h2','h3','h4','h5','h6'):
            self.out.append('\n')
        if tag in ('h1','h2','h3'): self.out.append('#' * {'h1':1,'h2':2,'h3':3}[tag] + ' ')
        if tag == 'li': self.out.append('- ')
        if tag == 'a': self.href = attrs.get('href')
        if tag == 'img': self.out.append(f"[img:{attrs.get('alt') or attrs.get('src','')}]")
    def handle_endtag(self, tag):
        if tag in ('style',): self.in_style=False
        if tag in ('script',): self.in_script=False
        if tag in ('p','div','section','article','header','footer','ul','ol','table','h1','h2','h3','h4','h5','h6'):
            self.out.append('\n')
        if tag == 'a' and self.href:
            self.out.append(f" ({self.href})")
            self.href=None
    def handle_data(self, data):
        if self.in_style or self.in_script: return
        text = ' '.join(data.split())
        if text: self.out.append(text + ' ')

def render(html_text, width=80):
    p = MiniHTMLParser(); p.feed(html_text)
    raw = ''.join(p.out)
    # collapse blank lines
    lines = [l.strip() for l in raw.splitlines()]
    out=[]; blank=False
    for l in lines:
        if not l:
            if not blank: out.append('')
            blank=True
        else:
            out.extend(textwrap.wrap(l, width=width) or [''])
            blank=False
    return '\n'.join(out).strip()

def fetch(url):
    if url.startswith('http://') or url.startswith('https://'):
        req = urllib.request.Request(url, headers={'User-Agent':'MiniBrowser/0.1'})
        with urllib.request.urlopen(req, timeout=10) as r:
            charset = r.headers.get_content_charset() or 'utf-8'
            return r.read().decode(charset, errors='ignore')
    else:
        with open(url) as f: return f.read()

if __name__ == '__main__':
    # demo: render a local sample
    sample = """<!doctype html><html><head><title>Demo</title><style>body{}</style></head>
    <body>
    <h1>Mini Browser</h1>
    <p>This is a <b>tiny</b> browser that parses HTML and renders text.</p>
    <ul><li><a href="https://example.com">Example link</a></li>
    <li>Second item</li></ul>
    <h2>Section</h2>
    <p>It ignores scripts and styles. <img alt="logo" src="logo.png"></p>
    <script>console.log('ignored')</script>
    </body></html>"""
    print(render(sample))
    print("\n--- live fetch: example.com ---")
    try:
        page = fetch('http://example.com')
        print(render(page)[:800])
        print("\nBrowser demo OK.")
    except Exception as e:
        print("Live fetch skipped:", e)
        print("Browser demo OK (local render).")

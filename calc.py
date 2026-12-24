"""Sums and conversions typed into the search: "15% of 85", "120 × 1.08",
"√144", "32°F in celsius", "5 miles in km", "€200 in usd"."""

import ast
import math
import operator
import re

OPS = {ast.Add: operator.add, ast.Sub: operator.sub, ast.Mult: operator.mul, ast.Div: operator.truediv, ast.Mod: operator.mod, ast.FloorDiv: operator.floordiv,
       ast.USub: operator.neg, ast.UAdd: operator.pos}
FUNCS = {"sqrt": math.sqrt, "sin": math.sin, "cos": math.cos, "tan": math.tan, "asin": math.asin, "acos": math.acos, "atan": math.atan, "log": math.log10, "ln": math.log,
         "abs": abs, "round": round, "floor": math.floor, "ceil": math.ceil, "exp": math.exp, "rad": math.radians, "deg": math.degrees}
NAMES = {"pi": math.pi, "e": math.e, "tau": math.tau}


def _value(n):
    if isinstance(n, ast.Expression):
        return _value(n.body)
    if isinstance(n, ast.Constant) and type(n.value) in (int, float):
        return n.value
    if isinstance(n, ast.Name) and n.id in NAMES:
        return NAMES[n.id]
    if isinstance(n, ast.UnaryOp) and type(n.op) in OPS:
        return OPS[type(n.op)](_value(n.operand))
    if isinstance(n, ast.BinOp):
        a, b = _value(n.left), _value(n.right)
        if isinstance(n.op, ast.Pow):
            if abs(b) > 1000 or abs(a) > 1e15 or (abs(a) > 1 and abs(b) * math.log10(abs(a)) > 300):
                raise ValueError("too big")
            return a ** b
        if type(n.op) in OPS:
            return OPS[type(n.op)](a, b)
    if isinstance(n, ast.Call) and isinstance(n.func, ast.Name) and not n.keywords:
        if n.func.id == "fact" and len(n.args) == 1:
            x = _value(n.args[0])
            if x == int(x) and 0 <= x <= 170:
                return math.factorial(int(x))
        elif n.func.id in FUNCS and 1 <= len(n.args) <= 2:
            return FUNCS[n.func.id](*[_value(a) for a in n.args])
    raise ValueError("not a sum")


def number(s):
    """1,5 and 1.5, 1,234.5 and 1 234,5: as people write numbers."""
    s = re.sub(r"(?<=\d)[ \u00a0\u202f'](?=\d{3}(?!\d))", "", s)
    if "," in s and "." in s:
        s = s.replace(",", "") if s.rfind(".") > s.rfind(",") else s.replace(".", "").replace(",", ".")
    elif re.fullmatch(r"[1-9]\d{0,2}(,\d{3}){2,}", s):
        s = s.replace(",", "")
    return s.replace(",", ".")


NUM = r"\d+(?:[ \u00a0\u202f'.,]\d+)*"


def show(x):
    """A number for people: no more digits than make sense, thousands apart."""
    if isinstance(x, complex) or x != x or x in (math.inf, -math.inf):
        raise ValueError("no number")
    if abs(x) >= 1e15 or (x and abs(x) < 1e-6):
        return re.sub(r"\.?0*e([+-])0*(\d+)", lambda m: " \u00d7 10^" + ("-" if m[1] == "-" else "") + m[2], "%.8e" % x)
    s = "%.10g" % x if abs(x) < 1e10 else "%.4f" % x
    if "e" in s:
        s = "%.10f" % x
    if "." in s:
        s = s.rstrip("0").rstrip(".")
    whole, _, rest = s.partition(".")
    sign, whole = ("-", whole[1:]) if whole.startswith("-") else ("", whole)
    if len(whole) > 4:
        whole = re.sub(r"(?<=\d)(?=(\d{3})+$)", "\u202f", whole)
    return sign + whole + ("." + rest if rest else "")


def plain(s):
    """What gets copied: without the thin spaces."""
    return s.replace("\u202f", "")


def calculate(text):
    """(what was understood, the answer) or None."""
    t = text.strip().rstrip("=").strip()
    if re.fullmatch(r"\d+(?:[-./]\d+){2,}", t):
        return None         # a date, a phone number, an address
    if len(t) > 200 or not re.search(r"\d|pi\b|\u03c0", t):
        return None
    s = t.lower().replace("\u00d7", "*").replace("\u00f7", "/").replace("\u2212", "-").replace("\u03c0", " pi ").replace("\u00b2", "^2").replace("\u00b3", "^3").replace(":", "/")
    s = re.sub(r"(?<=[\d)])\s*x\s*(?=[\d(.])", "*", s)
    s = re.sub(NUM, lambda m: number(m[0]), s)
    n = r"(\d+(?:\.\d+)?)"
    s = re.sub(n + r"\s*%\s*(?:of|z|zo)\s+", r"(\1/100)*", s)
    s = re.sub(r"(.+?)\s*([+-])\s*" + n + r"\s*%$", r"(\1)*(1\g<2>\3/100)", s)       # 80 + 20%
    s = re.sub(n + r"\s*%(?!\s*[\d(])", r"(\1/100)", s)
    s = re.sub(r"\u221a\s*" + n, r"sqrt(\1)", s).replace("\u221a", "sqrt")
    s = re.sub(n + r"\s*!", r"fact(\1)", s)
    s = re.sub(r"\bmod\b", "%", s).replace("^", "**")
    s = re.sub(r"(?<=[\d)])\s*(?=\(|sqrt|pi\b)", "*", s)
    if re.fullmatch(r"[\s\d.()]*", s) or re.search(r"[^\w\s.+*/%(),-]", s):
        return None         # a bare number is no sum
    try:
        x = _value(ast.parse(s.strip(), mode="eval"))
        return t, show(x)
    except (ValueError, SyntaxError, ZeroDivisionError, OverflowError, TypeError, RecursionError, MemoryError):
        return None


# ---- units: name -> (family, how many of the base unit, how it is written)
UNITS = {}


def _unit(family, factor, sign, *names):
    for n in names:
        UNITS[n] = (family, factor, sign)


for f, s, n in ((1, "m", "m meter meters metre metres"), (1000, "km", "km kilometer kilometers kilometre kilometres kms"), (0.01, "cm", "cm centimeter centimeters centimetre centimetres"),
                (0.001, "mm", "mm millimeter millimeters millimetre millimetres"), (1609.344, "mi", "mi mile miles"), (0.9144, "yd", "yd yard yards"), (0.3048, "ft", "ft foot feet '"),
                (0.0254, "in", "in inch inches \""), (1852, "nmi", "nmi"), (9.4607e15, "ly", "ly lightyear lightyears")):
    _unit("length", f, s, *n.split())
for f, s, n in ((1, "kg", "kg kilo kilos kilogram kilograms"), (0.001, "g", "g gram grams"), (1e-6, "mg", "mg milligram milligrams"), (1000, "t", "t ton tons tonne tonnes"), (0.45359237, "lb", "lb lbs pound pounds"),
                (0.028349523125, "oz", "oz ounce ounces"), (6.35029318, "st", "st stone stones"), (0.01, "dkg", "dkg dag deko")):
    _unit("weight", f, s, *n.split())
for f, s, n in ((1, "l", "l liter liters litre litres"), (0.001, "ml", "ml milliliter milliliters millilitre millilitres"), (0.1, "dl", "dl deciliter deciliters"), (3.785411784, "gal", "gal gallon gallons"), (0.946352946, "qt", "qt quart quarts"),
                (0.473176473, "pt", "pint pints"), (0.2365882365, "cup", "cup cups"), (0.0295735295625, "fl oz", "floz"), (0.01478676478, "tbsp", "tbsp tablespoon tablespoons"), (0.00492892159, "tsp", "tsp teaspoon teaspoons"), (1000, "m\u00b3", "m3")):
    _unit("volume", f, s, *n.split())
for f, s, n in ((1, "s", "s sec secs second seconds"), (60, "min", "min mins minute minutes"), (3600, "h", "h hr hrs hour hours"), (86400, "days", "d day days"), (604800, "weeks", "week weeks"), (31557600, "years", "year years"), (0.001, "ms", "ms millisecond milliseconds")):
    _unit("time", f, s, *n.split())
for f, s, n in ((1, "B", "b byte bytes"), (1e3, "KB", "kb kilobyte kilobytes"), (1e6, "MB", "mb megabyte megabytes"), (1e9, "GB", "gb gigabyte gigabytes"), (1e12, "TB", "tb terabyte terabytes"), (1024.0 ** 2, "MiB", "mib"), (1024.0 ** 3, "GiB", "gib"), (1024.0 ** 4, "TiB", "tib"), (0.125, "bit", "bit bits"), (125000, "Mbit", "mbit mbits")):
    _unit("data", f, s, *n.split())
for f, s, n in ((1, "m/s", "m/s mps"), (1 / 3.6, "km/h", "km/h kmh kph"), (0.44704, "mph", "mph"), (0.514444, "kn", "knot knots kn")):
    _unit("speed", f, s, *n.split())
for f, s, n in ((1, "m\u00b2", "m2 sqm"), (1e6, "km\u00b2", "km2"), (1e4, "ha", "ha hectare hectares"), (4046.8564224, "acres", "acre acres"), (0.09290304, "ft\u00b2", "ft2 sqft")):
    _unit("area", f, s, *n.split())
for f, s, n in ((1, "J", "j joule joules"), (1000, "kJ", "kj"), (4184, "kcal", "kcal calorie calories cal"), (3.6e6, "kWh", "kwh"), (3600, "Wh", "wh")):
    _unit("energy", f, s, *n.split())
for f, s, n in ((1e5, "bar", "bar bars"), (6894.757, "psi", "psi"), (101325, "atm", "atm"), (100, "hPa", "hpa mbar"), (1000, "kPa", "kpa")):
    _unit("pressure", f, s, *n.split())
for s, n in (("\u00b0C", "\u00b0c c celsius"), ("\u00b0F", "\u00b0f f fahrenheit"), ("K", "k kelvin")):
    _unit("temperature", 0, s, *n.split())
LIKELY = {"mi": "km", "ft": "m", "in": "cm", "yd": "m", "lb": "kg", "oz": "g", "st": "kg", "gal": "l", "\u00b0F": "\u00b0C", "mph": "km/h", "km": "mi", "kg": "lb", "\u00b0C": "\u00b0F", "km/h": "mph", "cup": "ml", "cm": "in", "acres": "ha", "psi": "bar"}
BY_SIGN = {u[2]: u for u in UNITS.values()}
MONEY = {"\u20ac": "EUR", "$": "USD", "\u00a3": "GBP", "\u00a5": "JPY", "k\u010d": "CZK", "z\u0142": "PLN", "\u20b9": "INR", "euro": "EUR", "euros": "EUR", "eur": "EUR", "dollar": "USD", "dollars": "USD", "pounds sterling": "GBP", "yen": "JPY", "koruna": "CZK", "korun": "CZK"}


def _kelvin(x, sign):
    return x + 273.15 if sign == "\u00b0C" else (x - 32) / 1.8 + 273.15 if sign == "\u00b0F" else x


def currency(word, rates):
    w = word.strip().lower()
    c = MONEY.get(w) or w.upper()
    return c if c == "EUR" or c in (rates or ()) or (not rates and w in MONEY) or (not rates and re.fullmatch(r"eur|usd|gbp|czk|pln|huf|chf|jpy|sek|nok|dkk|cad|aud|try|ron|bgn|inr|cny|krw|brl|mxn|nzd", w)) else None


def convert(text, rates=None, home="EUR"):
    """(what was understood, the answer), None, or "rates": it needs today's exchange rates first. rates: how much of each one euro is."""
    t = text.strip().rstrip("=?").strip()
    m = re.fullmatch(r"(?:convert\s+)?([\u20ac$\u00a3\u00a5\u20b9])?\s*(-?" + NUM + r")\s*([^\d\s][^\d]*?|m2|m3|km2|ft2)?(?:\s+(?:in|to|into|as|na|do|v)\s+|\s*(?:=|->|\u2192)\s*)([^\d]+?|m2|m3|km2|ft2)", t, re.I) \
        or re.fullmatch(r"([\u20ac$\u00a3\u00a5\u20b9])?\s*(-?" + NUM + r")\s*([^\d\s][^\d]*?|m2|m3|km2|ft2)?", t, re.I)
    if not m:
        return None
    lead, n, unit, to = (list(m.groups()) + [None])[:4]
    try:
        x = float(number(n))
    except ValueError:
        return None
    unit, to = (unit or "").strip(), (to or "").strip()
    a = UNITS.get(unit.lower()) if unit and not lead else None
    if a and unit == "M":
        a = None
    if a:
        b = UNITS.get(to.lower()) if to else BY_SIGN.get(LIKELY.get(a[2]))
        if a and not to and (len(unit) < 2 or not b):
            return None         # "5 m" may be anything
        if not b or b[0] != a[0]:
            return None
        if a[0] == "temperature":
            k = _kelvin(x, a[2])
            y = k - 273.15 if b[2] == "\u00b0C" else (k - 273.15) * 1.8 + 32 if b[2] == "\u00b0F" else k
            y = round(y, 2)
        else:
            y = x * a[1] / b[1]
            y = float("%.6g" % y) if y else 0.0
        return "%s %s" % (show(x), a[2]), "%s %s" % (show(y), b[2])
    c = currency(lead or unit, rates) if (lead or unit) else None
    if c:
        d = currency(to, rates) if to else (home if home != c else "USD" if c == "EUR" else "EUR")
        if not d or d == c:
            return None
        if not rates:
            return "rates"
        r = dict(rates, EUR=1.0)
        if c not in r or d not in r:
            return None
        y = x / r[c] * r[d]
        return "%s %s" % (show(x), c), "%s %s" % (show(round(y, 2)), d)
    return None

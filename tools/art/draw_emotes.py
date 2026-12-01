"""Original SVG emotes for The Racket: Codex-assisted vector work, no image-model output.
Install resvg-py==0.5.0, or provide its local installation with --renderer-path.
Example from project root:
  python tools/art/draw_emotes.py --output ArtSource/Emotes --renderer-path work/emote-render-deps
SVG paths are the editable source; PNGs are deterministic exports.
"""
from pathlib import Path
import argparse, hashlib, json, sys

SCRIPT_DIR = Path(__file__).resolve().parent
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--output', type=Path, default=SCRIPT_DIR, help='Folder for all six SVGs/PNGs and manifest.')
parser.add_argument('--renderer-path', type=Path, help='Optional local directory containing resvg_py.')
args = parser.parse_args()
HERE = args.output.resolve()
HERE.mkdir(parents=True, exist_ok=True)
local_renderer = args.renderer_path or (SCRIPT_DIR.parent / 'emote-render-deps')
if local_renderer.is_dir(): sys.path.insert(0, str(local_renderer.resolve()))
import resvg_py

INK='#30262b'; PAPER='#eddbb7'; ROSE='#c77f80'; GREY='#9b8c97'; TEAL='#477b70'; HAT='#b48b58'

def svg(body):
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="512" height="512" viewBox="0 0 512 512">
<title>Original The Racket cast emote</title>
<g stroke="{INK}" stroke-width="11" stroke-linejoin="round" stroke-linecap="round">{body}</g></svg>'''

def lou(cheers=False):
    # The oversized left ear, bent hat brim and two slightly unequal incisors identify Lou.
    body=f'''
<path fill="{TEAL}" d="M139 414 Q172 369 231 389 Q291 368 346 410 L373 473 Q251 496 122 469Z"/>
<path fill="{PAPER}" d="M184 400 L239 464 L282 399 L236 411Z"/>
<path fill="{ROSE}" stroke-width="8" d="M224 410 L244 409 L253 433 L240 462 L220 435Z"/>
<path fill="{GREY}" d="M173 150 C135 77 49 95 52 174 C49 237 114 265 164 224Z"/>
<path fill="{ROSE}" stroke-width="7" d="M139 150 C105 118 72 141 80 181 C85 215 114 224 142 210Z"/>
<path fill="{GREY}" d="M337 141 C388 83 450 123 435 184 C424 234 382 250 344 219Z"/>
<path fill="{ROSE}" stroke-width="7" d="M355 155 C390 124 418 145 406 181 Q392 217 364 207Z"/>
<path fill="{GREY}" d="M156 181 Q169 144 224 141 Q286 123 333 166 C364 199 364 270 360 304 C390 355 352 403 302 409 Q242 436 184 411 C129 410 104 365 129 317 C126 261 135 215 156 181Z"/>
<path fill="{HAT}" d="M173 108 L181 55 Q215 42 260 55 L299 50 Q326 65 327 114 L317 141 L178 137Z"/>
<path fill="{ROSE}" stroke-width="7" d="M178 108 Q244 122 323 104 L326 128 Q239 147 173 132Z"/>
<path fill="{HAT}" d="M139 132 Q217 151 342 124 Q366 131 366 144 Q244 174 137 151 Q124 142 139 132Z"/>
<path fill="none" stroke-width="6" d="M199 70 Q239 82 281 70"/>
'''
    if not cheers:
        body+=f'''
<path fill="none" stroke-width="15" d="M155 237 Q180 207 206 230 M279 226 Q305 195 334 226"/>
<path fill="none" stroke-width="7" d="M149 249 L167 253 M318 244 L338 236"/>
<path fill="{INK}" d="M169 313 C208 325 278 324 328 302 Q333 388 252 404 C199 400 176 364 169 313Z"/>
<path fill="{ROSE}" stroke-width="6" d="M210 386 Q220 351 251 363 Q278 345 293 381 Q250 411 210 386Z"/>
<path fill="{PAPER}" stroke-width="8" d="M215 321 L216 349 Q230 356 242 348 L243 320 M246 320 L249 350 Q266 353 276 343 L272 316"/>
<path fill="{PAPER}" d="M240 280 C205 252 153 266 143 298 Q133 328 177 338 Q212 342 240 310 Q270 339 315 327 Q350 313 329 286 Q303 260 267 278Z"/>
<path fill="{INK}" stroke-width="5" d="M226 276 Q246 264 268 275 Q274 291 248 303 Q223 297 226 276Z"/>
<path fill="none" stroke-width="7" d="M167 293 L115 279 M161 307 L101 307 M317 291 L369 272 M325 307 L380 305"/>
<path fill="none" stroke-width="10" d="M67 300 L45 285 M71 329 L42 333 M399 254 L420 235 M412 281 L443 277"/>
'''
    else:
        body+=f'''
<path fill="{PAPER}" d="M158 219 Q184 190 210 222 L208 272 Q172 284 153 256Z"/>
<path fill="{INK}" stroke-width="3" d="M185 221 C205 213 207 259 188 260 C175 255 175 228 185 221Z"/>
<path fill="none" stroke-width="14" d="M278 239 Q304 216 328 236"/>
<path fill="none" stroke-width="11" d="M150 202 Q174 185 204 194 M277 207 L326 191"/>
<path fill="{INK}" d="M178 321 Q243 367 309 309 Q302 381 249 389 Q198 388 178 321Z"/>
<path fill="{PAPER}" stroke-width="7" d="M221 328 L224 359 L242 362 L243 333 M247 333 L249 361 L267 355 L268 328"/>
<path fill="{PAPER}" d="M238 281 Q204 257 166 280 C124 311 166 345 207 327 L244 306 Q281 329 315 311 C342 290 300 269 269 278Z"/>
<path fill="{INK}" stroke-width="5" d="M229 277 Q247 267 266 280 Q267 294 246 300 Q224 291 229 277Z"/>
<path fill="none" stroke-width="7" d="M162 294 L117 282 M164 309 L111 311 M315 289 L345 273"/>
<path fill="{TEAL}" d="M312 412 Q346 382 369 363 L402 392 Q378 445 338 455Z"/>
<path fill="{PAPER}" d="M393 297 C459 267 491 307 470 349 Q453 372 416 358 L412 334 Q445 344 450 324 Q452 304 423 315Z"/>
<path fill="{HAT}" d="M348 274 L424 282 L420 387 Q378 411 345 384Z"/>
<path fill="{PAPER}" stroke-width="8" d="M345 286 C330 271 338 251 357 252 C357 229 385 225 396 241 C423 224 442 246 434 263 Q455 287 423 299 Q394 283 377 291 Q352 300 345 286Z"/>
<path fill="none" stroke="{PAPER}" stroke-width="9" d="M367 315 L365 368 M395 318 L394 368"/>
<path fill="{GREY}" d="M331 373 Q344 355 358 361 L378 374 Q389 391 372 402 Q353 412 335 399Z"/>
<path fill="none" stroke-width="6" d="M349 370 L361 385"/>
<path fill="none" stroke-width="10" d="M428 214 L442 196 M455 238 L479 233"/>
'''
    return svg('<g transform="rotate(-5 248 270)">'+body+'</g>')

suspect=svg(f'''
<path fill="{TEAL}" d="M201 325 Q147 367 173 413 Q129 428 145 460 Q249 494 365 459 Q387 429 338 411 Q361 370 311 339Z"/>
<path fill="{PAPER}" stroke-width="8" d="M207 357 Q264 378 318 351 L310 385 Q258 407 196 383Z M195 414 Q263 438 329 416 L337 441 Q261 460 185 441Z"/>
<path fill="{HAT}" d="M138 229 C69 217 67 309 130 308 L141 290 C97 300 94 243 137 249Z M367 239 C428 226 442 313 380 324 L366 305 C409 299 409 254 370 259Z"/>
<path fill="{TEAL}" d="M132 213 C118 157 175 119 251 133 Q337 126 369 185 C394 230 390 294 361 329 C321 373 205 384 148 330 Q115 285 132 213Z"/>
<path fill="{PAPER}" d="M148 237 Q186 215 226 233 L225 279 Q179 297 147 272Z M266 230 Q312 211 354 238 L354 278 Q305 300 269 275Z"/>
<path fill="{INK}" stroke-width="3" d="M203 238 C226 229 231 277 211 279 Q194 275 203 238Z M329 241 C351 230 356 277 336 281 Q320 277 329 241Z"/>
<path fill="{TEAL}" stroke-width="8" d="M141 230 Q180 218 230 246 L232 230 Q183 201 143 212Z M263 240 Q310 235 361 219 L356 203 Q300 211 266 225Z"/>
<path fill="none" stroke-width="14" d="M144 201 Q180 182 222 202 M267 191 Q310 171 351 192"/>
<path fill="none" stroke-width="8" d="M143 231 L129 215 M353 230 L372 216"/>
<path fill="{TEAL}" d="M151 299 C180 276 296 277 346 298 Q369 323 332 343 Q256 363 177 343 Q142 327 151 299Z"/>
<path fill="none" stroke-width="7" d="M180 323 Q234 341 303 319 L322 322 M204 302 L210 301 M282 302 L288 301"/>
<path fill="{TEAL}" d="M322 151 Q303 84 360 28 Q390 99 348 152Z"/>
<path fill="{ROSE}" stroke-width="7" d="M343 126 Q341 86 359 54 L360 110Z"/>
<path fill="#77465f" d="M118 183 C100 118 169 85 242 104 C304 79 364 114 379 175 Q355 214 260 212 Q170 213 118 183Z"/>
<path fill="none" stroke="{ROSE}" stroke-width="17" d="M135 144 Q190 185 251 182 M142 172 Q190 205 247 198 M271 183 Q323 160 357 137 M270 199 Q321 184 362 162"/>
<path fill="{HAT}" stroke-width="8" d="M237 150 Q256 125 274 155 Q285 188 258 210 Q231 189 237 150Z"/>
<path fill="{ROSE}" stroke-width="6" d="M247 159 Q257 145 265 162 L265 183 L257 194 L247 182Z"/>
<path fill="{HAT}" stroke-width="7" d="M179 353 L191 366 L207 360 L220 375 L238 365 L254 381 L274 367 L292 374 L310 358 L327 359"/>
''')

panic=svg(f'''
<path fill="#7c4655" d="M148 420 L189 379 L295 378 L345 422 L358 473 Q248 495 144 471Z"/>
<path fill="{PAPER}" d="M199 394 L247 448 L285 393 L249 414Z"/>
<path fill="{ROSE}" stroke-width="8" d="M237 412 L260 412 L273 455 L252 478 L227 451Z"/>
<path fill="{GREY}" d="M155 211 Q76 196 96 118 Q110 76 166 121 L197 185Z M314 179 Q341 98 399 132 Q448 185 377 224Z"/>
<path fill="{ROSE}" stroke-width="7" d="M147 183 Q112 175 122 137 L156 156Z M345 180 Q372 139 390 165 L377 197Z"/>
<path fill="{GREY}" d="M141 213 Q149 152 234 145 Q324 139 365 204 L384 252 L368 256 L394 285 L375 292 Q388 363 328 402 Q269 438 190 402 C133 378 117 331 126 284 L111 277 L133 257 L118 244Z"/>
<path fill="{INK}" stroke-width="7" d="M135 229 Q174 178 221 219 L254 254 Q272 195 325 213 Q374 222 374 275 Q341 321 286 290 L252 275 Q213 316 166 290Z"/>
<path fill="{PAPER}" stroke-width="8" d="M164 233 C171 194 224 209 229 247 C233 290 175 302 164 262Z M279 237 C291 199 344 218 348 254 C347 298 288 299 278 266Z"/>
<path fill="{INK}" stroke-width="3" d="M198 235 C211 234 214 267 201 269 C188 265 188 242 198 235Z M309 239 C323 236 325 269 312 272 C300 270 299 246 309 239Z"/>
<path fill="none" stroke-width="13" d="M165 197 L211 183 M288 182 L338 204"/>
<path fill="{PAPER}" d="M254 296 Q217 272 178 296 Q153 323 182 343 L232 342 Q253 325 276 346 Q324 356 344 327 C356 297 295 278 273 297Z"/>
<path fill="{INK}" stroke-width="6" d="M238 286 Q255 276 274 290 Q281 305 256 313 Q233 305 238 286Z"/>
<path fill="{INK}" stroke-width="8" d="M228 350 C236 326 266 330 280 351 Q296 387 272 406 Q250 423 226 401 Q212 378 228 350Z"/>
<path fill="{ROSE}" stroke-width="6" d="M234 395 Q251 377 273 398 Q257 418 234 395Z"/>
<path fill="{GREY}" d="M118 406 L107 355 Q91 320 107 307 Q118 298 130 315 Q123 289 140 286 Q155 286 162 314 Q159 288 177 290 Q190 297 190 326 L189 367 Q178 401 165 421Z"/>
<path fill="{GREY}" d="M329 423 Q308 393 310 360 L308 321 Q310 300 323 302 Q336 307 335 331 Q335 300 351 301 Q367 307 359 335 Q371 312 385 322 Q397 336 381 363 L377 413Z"/>
<path fill="none" stroke-width="6" d="M133 331 L139 353 M158 331 L164 351 M333 347 L329 363 M357 349 L350 369"/>
<path fill="#577584" d="M166 112 Q161 55 226 43 Q294 26 333 75 L342 104 Q257 132 166 112Z"/>
<path fill="#577584" d="M149 112 Q232 101 347 86 Q370 104 347 116 Q225 146 151 129Z"/>
<path fill="none" stroke-width="6" d="M226 48 L233 75"/>
<path fill="none" stroke-width="10" d="M104 71 L88 51 M145 62 L144 32 M393 100 L414 79"/>
<path fill="#577584" stroke-width="7" d="M419 227 Q447 259 430 274 Q407 285 405 264Z"/>
''')

gg=svg(f'''
<path fill="#46566c" d="M119 427 Q147 370 244 367 Q323 370 352 420 L371 473 Q247 491 105 471Z"/>
<path fill="{PAPER}" d="M184 388 L230 452 L274 390 L231 405Z"/>
<path fill="#a2545d" stroke-width="8" d="M221 408 L242 408 L254 443 L233 473 L213 443Z"/>
<path fill="{ROSE}" d="M149 189 C88 157 82 92 110 72 Q163 70 188 147Z M294 146 Q329 68 385 94 C405 130 362 178 332 190Z"/>
<path fill="#a2545d" stroke-width="7" d="M145 155 Q117 130 119 102 Q147 108 162 138Z M320 145 Q345 108 367 117 L343 153Z"/>
<path fill="{ROSE}" d="M151 163 Q192 128 259 144 C321 137 355 177 365 237 L382 298 C391 361 339 407 266 414 Q163 429 118 370 C81 324 116 261 120 219Z"/>
<path fill="none" stroke-width="13" d="M145 218 Q166 197 192 214 M274 214 Q299 191 326 215"/>
<path fill="none" stroke-width="17" d="M140 187 L190 190 M272 184 L324 175"/>
<path fill="#a2545d" stroke-width="9" d="M148 284 C153 235 221 230 258 240 C314 244 337 276 319 308 C298 347 202 349 163 318Z"/>
<path fill="{INK}" stroke-width="4" d="M187 275 Q205 258 214 278 L211 299 Q190 314 185 293Z M267 274 Q282 260 291 278 L285 300 Q264 308 263 289Z"/>
<path fill="none" stroke-width="10" d="M183 356 Q229 391 289 349"/>
<path fill="{PAPER}" stroke-width="7" d="M271 359 L282 382 Q297 386 304 374 L296 345Z"/>
<path fill="none" stroke-width="6" d="M132 303 L132 331 M123 308 L141 309 M123 323 L141 324"/>
<path fill="none" stroke-width="10" d="M206 143 Q197 114 212 115 M225 141 Q222 109 235 117 M245 142 Q251 111 263 126"/>
<path fill="#46566c" d="M324 405 L377 376 L424 425 L402 474 L340 468Z"/>
<path fill="{PAPER}" stroke-width="8" d="M336 401 L371 380 L407 421 L378 446Z"/>
<path fill="{ROSE}" d="M369 399 Q332 387 336 362 L351 321 L350 285 Q350 256 371 259 Q396 270 391 309 L432 304 Q462 311 459 331 L447 388 Q421 420 369 399Z"/>
<path fill="none" stroke-width="7" d="M396 328 L450 329 M391 351 L446 352 M387 373 L436 374"/>
<path fill="none" stroke-width="9" d="M406 257 L420 236 M434 277 L459 268"/>
''')

taunt=svg(f'''
<path fill="#70465e" d="M127 433 Q165 380 233 386 Q303 373 349 415 L377 472 Q242 492 119 474Z"/>
<path fill="{PAPER}" d="M193 394 L243 464 L280 397 L241 419Z"/>
<path fill="{HAT}" stroke-width="8" d="M239 415 Q197 389 181 411 Q182 445 239 428 Q276 449 297 421 Q285 396 239 415Z"/>
<path fill="{PAPER}" d="M153 169 C75 124 99 51 142 28 Q122 87 192 111Z M299 112 C368 86 376 51 361 31 Q431 59 397 125 L351 166Z"/>
<path fill="#bf695f" d="M149 190 L80 168 L120 239 L164 250 M343 188 L418 150 L384 232 L345 252"/>
<path fill="{ROSE}" stroke-width="7" d="M125 216 L103 188 L145 204 M369 214 L392 181 L352 208"/>
<path fill="#bf695f" d="M156 145 Q200 104 259 124 Q326 109 357 166 C385 211 370 290 344 339 Q313 397 250 407 C183 401 144 356 130 302 Q105 214 156 145Z"/>
<path fill="{PAPER}" d="M155 225 Q188 193 225 216 L226 255 Q190 286 152 256Z"/>
<path fill="{INK}" stroke-width="3" d="M201 220 C219 215 221 251 207 254 Q193 249 201 220Z"/>
<path fill="none" stroke-width="14" d="M276 238 Q303 218 326 230"/>
<path fill="none" stroke-width="15" d="M148 198 Q177 174 215 186 M269 195 L330 172"/>
<path fill="{ROSE}" stroke-width="8" d="M241 240 Q262 228 273 253 L281 279 Q263 297 238 280Z"/>
<path fill="{INK}" d="M156 307 Q236 345 330 292 Q320 365 257 380 Q191 379 156 307Z"/>
<path fill="{PAPER}" stroke-width="7" d="M179 317 L194 346 L207 326 M294 313 L299 339 L315 303"/>
<path fill="{ROSE}" stroke-width="7" d="M237 354 Q255 337 267 353 Q289 343 292 363 L281 400 Q252 423 231 398Z"/>
<path fill="none" stroke-width="6" d="M264 361 L259 389"/>
<path fill="{INK}" stroke-width="4" d="M213 402 L235 411 L252 407 L241 436 L224 427Z"/>
<path fill="none" stroke-width="10" d="M95 274 L67 266 M404 269 L435 252"/>
''')

ART={'laugh':lou(), 'suspect':suspect, 'panic':panic, 'gg':gg, 'taunt':taunt, 'cheers':lou(True)}
CAST={'laugh':'LuckyLou','suspect':'MadameVex','panic':'Rook','gg':'BigTony','taunt':'Devil','cheers':'LuckyLou'}
for ident,source in ART.items():
    (HERE/f'{ident}.svg').write_text(source, encoding='utf-8')
    (HERE/f'{ident}.png').write_bytes(resvg_py.svg_to_bytes(svg_string=source, width=512, height=512, skip_system_fonts=True))

manifest={'title':'The Racket original drawn cast emotes','version':1,
    'authorship':'Original SVG paths authored in code for this project; no image-model output or third-party assets.',
    'authoring':'Codex-assisted vector work',
    'format':'512x512 RGBA PNG; transparent; no text; SVG editable sources',
    'renderer':'resvg-py 0.5.0; deterministic vector rasterization',
    'style':'Asymmetric silhouettes, dark irregular outlines, flat muted ink and paper palette. No gradients or glossy shading.',
    'regenerate':'python tools/art/draw_emotes.py --output ArtSource/Emotes --renderer-path work/emote-render-deps',
    'dependency':'resvg-py==0.5.0 (system install is also supported; then omit --renderer-path)',
    'files':[{'id':k,'cast':CAST[k],'source':f'{k}.svg','png':f'{k}.png','sha256':hashlib.sha256((HERE/f'{k}.png').read_bytes()).hexdigest()} for k in ART]}
(HERE/'manifest.json').write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
print('Wrote six original SVG sources and six transparent 512px PNGs.')

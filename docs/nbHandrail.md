# nbHandrail

nbHandrail models a handrail along a flat path in a few seconds. Run it and the window leads you through three steps: the path, the style, then the options. Press Enter to bake at any point once there is a path. Every style starts from sensible dimensions, so the first result is usable straight away, and every dimension can be changed before you bake.

## 1. Give the path

Path is at the top of the window, with two buttons. The window steps aside while you pick and comes back when you are done.

- Select curves: pick flat lines or polylines in the model and press Enter. Each one becomes a run of handrail.
- Draw: click the corners in the viewports. Press Enter to finish, or click Close on the command line to go all the way round. Undo takes back the last point. The drawn path is kept with the handrail; no curve is added to the model.
- Lines or polylines that are selected before you run nbHandrail are used straight away.
- Click either button again to replace the path.
- Once there is a path, the viewports show a dashed stand-in railing along it, so you can check it before choosing a style.
- Every point of the path gets a post, so add a point wherever you want a post. Between points, each straight stretch is split into equal bays no longer than the post spacing.
- For now the path must be flat and made of straight lines. Stairs, slopes and curves will come later.

## 2. Choose a style

Style opens with large drawings of the six styles. The one you used last is highlighted, so pressing Enter now bakes it straight away. Click a style (even the highlighted one) and the drawings slide up into a small strip, Options and Details open, and the viewports show the real handrail. Click another style in the strip at any time.

- Bars: posts, a top and a bottom rail, vertical bars between them.
- Glass: frameless glass panes standing in a base channel, with a cap on top. No posts.
- Tube: round posts and a round top rail, with open mid-rails.
- Cable: posts and a flat top rail with horizontal steel cables.
- Panel: posts and a top rail with a framed infill panel in each bay.
- Zig-zag: posts and rails with a zig-zag of round rods between them.

## 3. Options and details

Options holds the dimensions you change most: the height, the post spacing (for glass, the largest pane width) and the one setting that defines the style, such as the largest gap between bars. Details holds the rest: post and rail shapes and sizes, the bottom rail, the gap at the floor and the sizes of the infill.

- Hover over a label to see what it measures.
- All lengths are shown in the model's units and kept in millimetres, so the same settings work in a millimetre or a metre model.
- Ends sets how an open run meets the building. Post puts an end post at each end. Wall leaves the end posts out, so the rails run into the wall. Wall tabs set the end post a tab length in from the wall, with two short tabs fixing it to the wall.
- Post base sets where the posts start. Floor: on the floor. Raised: at the floor gap, so the railing floats; Support feet adds a foot with a base plate under each post. Embedded: the posts continue below the floor by the embed depth, for cast-in or core-drilled fixing.
- The status line under the buttons counts the posts and bays, and warns when a bay is too short for its infill. Hover over it for the details.

## Remembering and resetting

Each style remembers its own settings, so switching from Bars to Glass and back keeps what you set for Bars. Reset (beside Options) puts the current style back to its defaults; the ⋯ menu can also reset every style.

## Presets

A preset is a saved configuration: a style and all its dimensions. Presets are kept for your Windows user, so they are there in every file.

- Presets, then Save as preset…, saves the current configuration under a name.
- Click a preset in the Presets menu to load it.
- Export current… writes the configuration to a file you can send to a colleague; Import… adds such a file to your presets.
- Open presets folder shows where they are kept.

## What gets baked

The handrail is added as one block on the nbHandrail layer, with its parts on the sub-layers Posts, Rails, Infill and Glass. Repeated parts (posts, bars, panes of the same size) are nested blocks, which keeps the file small.

- To change a handrail later, select it and run nbHandrail. The window opens with its path, style and options; Update replaces it.
- Baking is one undo step.

## The preview

The eye in the window's header shows or hides the handrail in the viewports. Only one Numbat tool shows its preview at a time, so its colours never mix with nbAF's or nbGFA's. Show dimensions in the ⋯ menu draws the run lengths, the bays and the height.

## Try it

Type nbHandrailDemo for one example of each style, each showing something different: a corner with wall tabs, a closed loop, wall ends, a raised railing on feet with a post added mid-run, and two separate runs. Select one and run nbHandrail to change it.

## For macros

-nbHandrail asks for the path and the style on the command line and bakes with that style's saved settings.

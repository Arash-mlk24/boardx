# Avatar prompts

BoardX offers 20 profile pictures. Generate each one, name it `avatar-01` … `avatar-20`, and drop the files into
`BoardX/wwwroot/avatars/`. PNG, WebP or JPG all work (PNG wins if several exist). They show at 32–64 px inside a
circle, so keep one centred subject and a plain background.

## Shared style (prepend to every prompt)

> Friendly flat vector illustration of a character head-and-shoulders portrait, centred, soft geometric shapes,
> smooth gradients, a single solid pastel background colour, no text, no border, no watermark, square 1024×1024,
> works when cropped to a circle.

## The 20

1. A smiling woman with a short curly afro and round glasses, mustard sweater, teal background.
2. A bearded man with a warm smile, beanie hat and a navy hoodie, soft coral background.
3. A young woman with a long black braid and gold hoop earrings, emerald jacket, pale yellow background.
4. A cheerful older man with white hair, white moustache and a bow tie, lilac background.
5. A woman wearing a hijab in dusty rose with a calm friendly look, cream blouse, mint background.
6. A teenage boy with messy ginger hair and freckles, green t-shirt, sky-blue background.
7. A woman with a sleek silver bob and bold red lipstick, charcoal blazer, peach background.
8. A man with a shaved head, thick dark beard and headphones around his neck, orange hoodie, indigo background.
9. A girl with two space-bun hairstyles and star-shaped clips, purple cardigan, light turquoise background.
10. A man with a neat side parting, round tortoiseshell glasses and a checked shirt, sage-green background.
11. A woman with long wavy auburn hair and a floral headband, denim jacket, butter-yellow background.
12. A man with a turban in deep blue, trimmed beard and a gentle smile, cream shirt, soft pink background.
13. A woman with a high ponytail, sporty zip-up top and a confident grin, fuchsia and white, pale blue background.
14. An elderly woman with gray curls, cat-eye glasses and a pearl necklace, lavender cardigan, warm beige background.
15. A young man with dreadlocks tied back and a small stud earring, mustard hoodie, deep teal background.
16. A person with a androgynous short pixie cut, dyed mint hair and a tiny nose ring, black turtleneck, peach background.
17. A man with a big friendly moustache, flat cap and suspenders, brown tones, light mint background.
18. A woman with a side-swept fringe, bright red-framed glasses and a polka-dot blouse, navy background.
19. A cartoon fox in a tiny collared shirt, friendly eyes, warm orange fur, dusty blue background.
20. A cartoon robot with a round screen face showing a happy smile, little antenna, rounded silver body, soft violet background.

## Tips

- Generate in a batch with the same model and settings so the set looks consistent.
- Ask for variations until the face sits near the centre; the circular crop trims the corners.
- The shipped files are downscaled to 256 px; the full-size originals are kept in `docs/brand/originals/` (git-ignored).

---
paths:
  - "Project_Cozy/Assets/Art/UI/**"
  - "Project_Cozy/Assets/Art/World/**"
  - "Project_Cozy/Assets/Art/Decorations/**"
  - "Project_Cozy/Assets/Art/Backgrounds/**"
  - "Project_Cozy/Assets/Art/Characters/**"
  - "Project_Cozy/Assets/Prefabs/Decorations/**"
  - "Project_Cozy/Assets/Prefabs/Backgrounds/**"
---

# 그림을 두는 곳과 참조하는 방식

그림을 어디에 두고 게임이 그것을 어떻게 가리키는지를 정합니다. 시스템마다 다른 규약은 각 문서에 있고, 여기서는 링크만 둡니다.

## 그림은 `Assets/Art` 한 곳에 모읍니다

예전에는 그림이 `Art/`, `Resources/`, `Assets/Assets/*_from_figma` 등에 흩어져 있었습니다. 같은 종류의 그림이 여러 폴더에 있어 어디를 봐야 할지, 새 그림을 어디에 넣을지가 매번 갈렸습니다. 그래서 `Assets/Art` 한 곳에 모으고, 그 안을 쓰는 시스템별로 나누기로 했습니다(2026-12-27). 새 폴더를 만들지 않고 `Art/`를 고른 것은 그림 대부분과 아트의 작업이 이미 그곳에 있었기 때문입니다.

- **`UI/`** 는 화면 UI에 쓰는 그림입니다. 안을 나누는 기준은 [figma.md](../figma.md)의 "아트 리소스 내려받기"에 있습니다.
- **`Characters/`** 는 캐릭터마다 폴더 하나입니다. 안의 구성과 이름 규칙은 [Art/Characters/CLAUDE.md](../../../Project_Cozy/Assets/Art/Characters/CLAUDE.md)에 있습니다.
- **`World/`** 는 캐릭터·장식·배경을 뺀 나머지 월드 그림입니다(구름, 이펙트, 클릭 안내 등). 세 가지는 그림이 많고 규약이 따로 있어 자기 폴더를 둡니다.
- **`Decorations/`, `Backgrounds/`** 는 상점에서 파는 장식과 배경의 그림입니다. 이름 규칙은 아래 절에 있습니다.

## 상품은 이름 하나로 이어집니다

상품 하나의 파일은 모두 같은 이름을 씁니다. 이름만 보고 짝을 찾을 수 있게 하려는 것입니다. 예전에는 상품마다 폴더를 두고 안의 파일 이름이 모두 `decoration.prefab`·`store_thumbnail.png`여서, Unity에서 이름으로 찾거나 고를 때 어느 상품의 것인지 보이지 않았습니다.

| 파일 | 자리 |
|---|---|
| 프리팹 | `Assets/Prefabs/Decorations/<상품 이름>.prefab`, 배경은 `Assets/Prefabs/Backgrounds/` |
| 상점 썸네일 | `Assets/Art/Decorations/Thumbnails/<상품 이름>.png`, 배경은 `Assets/Art/Backgrounds/Thumbnails/` |
| 화면에 놓이는 그림 | `Assets/Art/Decorations/Sprites/`, 배경은 `Assets/Art/Backgrounds/Sprites/` |

- **프리팹만 `Prefabs/`에 둡니다**(2026-12-27 국기님 결정). 에셋과 프리팹을 섞지 않는다는 규칙을 장식·배경에도 똑같이 적용한 것입니다([prefabs.md](prefabs.md)).
- **화면에 놓이는 그림에는 끝말을 붙입니다.** 여러 장식이 든 그림은 `_Sheet`, 장식 하나짜리는 `_Sprite`, 배경은 `_BG`입니다. 썸네일과 이름이 같으면 인스펙터에서 바꿔 넣기 쉽기 때문입니다. 썸네일은 상품 생성 메뉴가 이름으로 찾으므로 끝말을 붙이지 않습니다.
- 테마 폴더로 한 번 더 나누지 않습니다. 그림이 적고, 이름 앞에 이미 테마가 있습니다.
- 상품 id와 생성 메뉴의 동작은 [decoration-placement.md](decoration-placement.md)에 있습니다.

## 그림은 인스펙터로 직접 참조합니다

프리팹이나 ScriptableObject의 칸에 그림을 넣습니다. 경로 문자열로 읽지 않습니다. 직접 참조는 파일을 옮기거나 이름을 바꿔도 이어지고(경로 문자열은 오류 없이 끊깁니다), 쓰지 않는 그림이 빌드에 들어가지 않습니다. `Resources/` 안의 에셋은 쓰든 안 쓰든 빌드에 들어갑니다.

예외는 둘뿐입니다.

- **소녀 클립 세트**는 `Resources` 경로로 읽습니다. 변신할 때만 메모리에 올리기 위해서입니다([character-girl-form.md](character-girl-form.md)).
- **도감 사진**은 에셋이 아니라, 도감 툴이 사진까지 암호화해 한 파일로 묶은 `collection.dat`에서 읽습니다.

## 안 쓰는 그림은 지우지 않고 `Art/Old`로 옮깁니다

`Art/Old`는 게임이 쓰지 않는 그림을 모아 두는 곳입니다. 다시 쓸 수 있어서 지우지 않습니다(2026-12-27 국기님 결정).

- **`Old`의 그림을 새 작업에서 참조하지 않습니다.** 다시 쓰려면 먼저 제자리로 옮깁니다. `Old`에 있는 것은 아무도 쓰지 않는다고 믿을 수 있어야 정리한 뜻이 있습니다.
- 한 테마나 외부 샘플로 온 묶음은 폴더째 이름 그대로 두고, 낱장은 `Art/`와 같은 이름의 폴더(`UI`, `Characters`, `Decorations`, `Backgrounds`, `World`) 아래에 둡니다.
- 아트 샘플 씬이나 옛 테스트 씬만 쓰는 그림도 여기에 듭니다.

- **F#'s steps as a union pin on threads and take a precondition per case.** `Steps.thread` and
  `Steps.first` take a union's cases, as `example` does, so a failure on threads pins
  `Steps.thread [Move ("London", "NewYork", 1L)]`, which compiles and replays, and a pin by name
  on threads notes `Steps.each`. After `Steps.each`, `Steps.onlyWhen (fun state step -> …)`
  says which cases the state allows, as C#'s `.When` does after a typed step. And
  `Domain.withMember` names a union case's field by matching it,
  `<@ fun (Move (quantity = quantity)) -> quantity @>`.
